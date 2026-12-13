using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Builder;

/// <summary>
/// Builds a <see cref="GedcomDocument"/> in code with chained calls.
/// </summary>
/// <remarks>
/// <para>
/// A record joins the document when its <c>Add</c> method is called, and each record list is in call order. The calls need
/// not be chained: a record builder can be kept, and what it is given before <see cref="Build"/> counts.
/// </para>
/// <para>
/// Empty or white-space text (a name, date, place, title, file path or format) counts as none. White space around a date or
/// a format is removed.
/// </para>
/// <para>
/// Every xref is given between <c>@</c> signs, as in <c>@I1@</c>, and is checked by the call that receives it. In GEDCOM 7.0
/// the part between them holds only the letters <c>A</c> to <c>Z</c>, digits and <c>_</c>. In 5.5.1 it holds no white space,
/// control character or <c>@</c>, and does not start with <c>#</c>. An empty xref is malformed. <c>@VOID@</c>, the pointer to
/// no record, is a GEDCOM 7.0 form: a 5.5.1 builder refuses it as a family member.
/// </para>
/// </remarks>
public sealed class GedcomBuilder
{
    private readonly GedcomSpecVersion _version;
    private readonly HashSet<string> _xrefs = new(StringComparer.Ordinal);
    private readonly List<IndividualBuilder> _individuals = [];
    private readonly List<FamilyBuilder> _families = [];
    private readonly List<MultimediaBuilder> _multimedia = [];

    /// <summary>Creates a builder with no records.</summary>
    /// <param name="version">The GEDCOM version of the built documents, their <see cref="GedcomDocument.SourceVersion"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public GedcomBuilder(GedcomSpecVersion version = GedcomSpecVersion.Gedcom70)
    {
        if (version is not (GedcomSpecVersion.Gedcom551 or GedcomSpecVersion.Gedcom70))
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unknown GEDCOM version.");
        }

        _version = version;
    }

    /// <summary>Adds an individual.</summary>
    /// <remarks>
    /// The name is built as <c>Given /Surname/</c> with the two parts also as name pieces; with neither part the individual
    /// has no name. Slashes and white space around a part are removed, so <c>/Smith/</c> is the surname <c>Smith</c>. A
    /// slash inside a part would end the surname early, so it becomes a space in the full name; the name piece keeps it. A
    /// part of slashes only counts as none.
    /// </remarks>
    /// <param name="xref">The xref of the new record.</param>
    /// <param name="givenName">The given name, or null for none.</param>
    /// <param name="surname">The surname, with or without slashes around it, or null for none.</param>
    /// <param name="sex">The sex, or null to leave it out.</param>
    /// <returns>A builder for the individual.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="xref"/> is null, <c>@VOID@</c> or malformed, or a record of any type already has it.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sex"/> is not a defined value.</exception>
    public IndividualBuilder AddIndividual(string xref, string? givenName = null, string? surname = null, Sex? sex = null)
    {
        var builder = new IndividualBuilder(this, xref, givenName, surname, sex);
        Register(xref);
        _individuals.Add(builder);
        return builder;
    }

    /// <summary>Adds a family.</summary>
    /// <remarks>
    /// The members may be added later, or not at all: a reference to an individual that is not added is kept, and so is
    /// <c>@VOID@</c> in GEDCOM 7.0.
    /// </remarks>
    /// <param name="xref">The xref of the new record.</param>
    /// <param name="husbandXref">The xref of the husband or first partner, or null for none.</param>
    /// <param name="wifeXref">The xref of the wife or second partner, or null for none.</param>
    /// <returns>A builder for the family.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="xref"/> is null, <c>@VOID@</c> or malformed, or a record of any type already has it; or
    /// <paramref name="husbandXref"/> or <paramref name="wifeXref"/> is malformed, or <c>@VOID@</c> in a 5.5.1 builder.
    /// </exception>
    public FamilyBuilder AddFamily(string xref, string? husbandXref = null, string? wifeXref = null)
    {
        ThrowIfBadMember(husbandXref, nameof(husbandXref));
        ThrowIfBadMember(wifeXref, nameof(wifeXref));
        var builder = new FamilyBuilder(this, xref, husbandXref, wifeXref);
        Register(xref);
        _families.Add(builder);
        return builder;
    }

    /// <summary>Adds a multimedia record with one file.</summary>
    /// <remarks>
    /// GEDCOM requires a path and a format for the file. Neither is made up when it is missing, and a record given no path,
    /// title or format has no file.
    /// </remarks>
    /// <param name="xref">The xref of the new record.</param>
    /// <param name="title">The title of the file, or null for none.</param>
    /// <param name="filePath">The path or URL of the file, or null for none.</param>
    /// <param name="format">The format of the file, or null for none; see <see cref="MultimediaBuilder.WithFormat"/>.</param>
    /// <returns>A builder for the multimedia record.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="xref"/> is null, <c>@VOID@</c> or malformed, or a record of any type already has it.
    /// </exception>
    public MultimediaBuilder AddMultimedia(string xref, string? title = null, string? filePath = null, string? format = null)
    {
        var builder = new MultimediaBuilder(this, xref, title, filePath, format);
        Register(xref);
        _multimedia.Add(builder);
        return builder;
    }

    /// <summary>Builds a document with every record added so far.</summary>
    /// <remarks>
    /// <para>
    /// Every individual that a family names gets its link back to the family (<c>FAMS</c> or <c>FAMC</c>). Each call gives a
    /// new document that shares nothing with earlier ones.
    /// </para>
    /// <para>
    /// The names and events of individuals have a <see cref="GedcomElement.SourceOrder"/>, from 0 up, so that they are
    /// written before the individual's other structures, such as the family links. Names and events added to the document
    /// later need none: each list is written in its own order.
    /// </para>
    /// <para>
    /// The header holds only what the version requires. In GEDCOM 5.5.1 that includes a source system, <c>Gedcom.Vector</c>,
    /// and a submitter, so the document then also has a submitter record named <c>Unknown</c>. Replace them as needed.
    /// </para>
    /// </remarks>
    /// <returns>The document.</returns>
    /// <exception cref="ArgumentException">
    /// A target of <see cref="MultimediaBuilder.LinkTo"/> is not the xref of an added individual or family.
    /// </exception>
    public GedcomDocument Build()
    {
        var document = new GedcomDocument { SourceVersion = _version };
        var individuals = new Dictionary<string, Individual>(_individuals.Count, StringComparer.Ordinal);
        foreach (var builder in _individuals)
        {
            var individual = builder.BuildRecord();
            individuals.Add(individual.Xref, individual);
            document.Individuals.Add(individual);
        }

        var families = new Dictionary<string, Family>(_families.Count, StringComparer.Ordinal);
        foreach (var builder in _families)
        {
            var family = builder.BuildRecord();
            families.Add(family.Xref, family);
            document.Families.Add(family);
            LinkMembers(family, individuals);
        }

        foreach (var builder in _multimedia)
        {
            var multimedia = builder.BuildRecord(_version);
            document.Multimedia.Add(multimedia);
            foreach (var target in builder.Targets)
            {
                var media = individuals.TryGetValue(target, out var individual) ? individual.Media
                    : families.TryGetValue(target, out var family) ? family.Media
                    : throw new ArgumentException($"The multimedia record {Describe(multimedia.Xref)} links to {Describe(target)}, which is not an added individual or family.");
                media.Add(new MultimediaLink { MultimediaXref = multimedia.Xref });
            }
        }

        AddHeader(document);
        return document;
    }

    /// <summary>Returns <paramref name="text"/>, or null when it is empty or white space.</summary>
    internal static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    /// <summary>Returns <paramref name="text"/> without white space at either end, or null when it is empty or white space.</summary>
    internal static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Returns whether <paramref name="xref"/> is <c>@VOID@</c>, the pointer to no record.</summary>
    internal static bool IsVoid(string xref) => xref == GedcomValueCodec.VoidPointer;

    /// <summary>
    /// Throws when the xref of a family member is malformed, or is <c>@VOID@</c> in a 5.5.1 builder: GEDCOM 5.5.1 has no
    /// pointer to no record. Null is allowed.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="xref"/> is malformed, or <c>@VOID@</c> in GEDCOM 5.5.1.</exception>
    internal void ThrowIfBadMember(string? xref, string parameterName)
    {
        ThrowIfMalformed(xref, parameterName);
        if (_version == GedcomSpecVersion.Gedcom551 && xref is not null && IsVoid(xref))
        {
            throw new ArgumentException("@VOID@ is a GEDCOM 7.0 pointer; a GEDCOM 5.5.1 family cannot have it as a member.", parameterName);
        }
    }

    /// <summary>Throws when <paramref name="xref"/> is not null and is malformed. The message never shows the value, which could be anything.</summary>
    /// <exception cref="ArgumentException"><paramref name="xref"/> is malformed.</exception>
    internal void ThrowIfMalformed(string? xref, string parameterName)
    {
        if (xref is not null && !IsWellFormed(xref))
        {
            throw new ArgumentException(
                _version == GedcomSpecVersion.Gedcom70
                    ? "An xref must be like @I1@: between @ signs, with only the letters A to Z, digits and underscores."
                    : "An xref must be like @I1@: between @ signs, without spaces, control characters or another @, and not starting with #.",
                parameterName);
        }
    }

    private static void LinkMembers(Family family, Dictionary<string, Individual> individuals)
    {
        var husband = Find(family.Husband);
        var wife = Find(family.Wife);
        husband?.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = family.Xref });
        if (wife != husband)
        {
            wife?.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = family.Xref });
        }

        foreach (var child in family.ChildrenOrNull ?? [])
        {
            Find(child)?.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = family.Xref });
        }

        Individual? Find(IndividualReference? reference) =>
            reference?.Xref is { } xref ? individuals.GetValueOrDefault(xref) : null;
    }

    // Names a well-formed xref in a message, unless it is too long for one.
    private static string Describe(string xref) => DiagnosticArguments.SafeXref(xref) ?? "(a long xref)";

    private bool IsWellFormed(string xref)
    {
        if (_version == GedcomSpecVersion.Gedcom70)
        {
            return GedcomValueCodec.IsXref70(xref);
        }

        // Spaces are valid in 5.5.1, but few programs read them, so the builder makes none.
        if (xref.Contains(' ') || !GedcomValueCodec.IsPointer(xref, _version))
        {
            return false;
        }

        foreach (var c in xref)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }

    // Sets every header line the writer would otherwise add and report, and the HEAD.SOUR and HEAD.SUBM 5.5.1 requires.
    private void AddHeader(GedcomDocument document)
    {
        var header = document.Header;
        if (_version == GedcomSpecVersion.Gedcom70)
        {
            header.Format = new GedcomFormat { Version = "7.0" };
            return;
        }

        var submitter = new SubmitterRecord { Xref = FindFreeSubmitterXref(), Name = "Unknown" };
        document.Submitters.Add(submitter);
        header.Format = new GedcomFormat { Version = "5.5.1", Form = new GedcomForm { Name = "LINEAGE-LINKED" } };
        header.CharacterSet = "UTF-8";
        header.SourceSystem = new HeaderSource { Id = "Gedcom.Vector" };
        header.SubmitterXref = submitter.Xref;
    }

    // Also avoids the xrefs of family members that were not added, so that none of them points to the submitter.
    private string FindFreeSubmitterXref()
    {
        var used = new HashSet<string>(_xrefs, StringComparer.Ordinal);
        foreach (var family in _families)
        {
            used.UnionWith(family.MemberXrefs);
        }

        for (var n = 1; ; n++)
        {
            var xref = "@U" + n.ToString(CultureInfo.InvariantCulture) + "@";
            if (!used.Contains(xref))
            {
                return xref;
            }
        }
    }

    private void Register(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        ThrowIfMalformed(xref, nameof(xref));
        if (IsVoid(xref))
        {
            throw new ArgumentException("A record cannot have the xref @VOID@, which points to no record.", nameof(xref));
        }

        if (!_xrefs.Add(xref))
        {
            throw new ArgumentException($"A record with the xref {Describe(xref)} already exists.", nameof(xref));
        }
    }
}
