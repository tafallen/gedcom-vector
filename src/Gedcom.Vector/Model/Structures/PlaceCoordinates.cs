using System.Globalization;

namespace Gedcom.Vector.Model;

/// <summary>
/// The map coordinates of a place (<c>MAP</c>, 7.0 <c>MAP</c>, 5.5.1 <c>PLACE_LATITUDE</c> and <c>PLACE_LONGITUDE</c>).
/// <see cref="Latitude"/> and <see cref="Longitude"/> keep the text as written (<c>N18.150944</c>); the degrees are
/// parsed on first use.
/// </summary>
public sealed class PlaceCoordinates : GedcomElement
{
    private string? _latitude;
    private string? _longitude;
    private double? _latitudeDegrees;
    private double? _longitudeDegrees;
    private bool _latitudeParsed;
    private bool _longitudeParsed;

    /// <summary>Gets or sets the latitude as written (<c>LATI</c>, 7.0 <c>LATI</c>): <c>N</c> or <c>S</c> and a decimal number of degrees. Setting it discards the cached <see cref="LatitudeDegrees"/>.</summary>
    public string? Latitude
    {
        get => _latitude;
        set
        {
            _latitude = value;
            _latitudeParsed = false;
        }
    }

    /// <summary>Gets or sets the longitude as written (<c>LONG</c>, 7.0 <c>LONG</c>): <c>E</c> or <c>W</c> and a decimal number of degrees. Setting it discards the cached <see cref="LongitudeDegrees"/>.</summary>
    public string? Longitude
    {
        get => _longitude;
        set
        {
            _longitude = value;
            _longitudeParsed = false;
        }
    }

    /// <summary>
    /// Gets the latitude in degrees, north positive and south negative, from <c>N</c> or <c>S</c> and a decimal number
    /// between 0 and 90 (the invariant culture); null when <see cref="Latitude"/> is missing or malformed. Parsed on the
    /// first access and cached until <see cref="Latitude"/> changes.
    /// </summary>
    public double? LatitudeDegrees
    {
        get
        {
            if (!_latitudeParsed)
            {
                _latitudeDegrees = ParseDegrees(_latitude, 'N', 'S', 90);
                _latitudeParsed = true;
            }

            return _latitudeDegrees;
        }
    }

    /// <summary>
    /// Gets the longitude in degrees, east positive and west negative, from <c>E</c> or <c>W</c> and a decimal number
    /// between 0 and 180 (the invariant culture); null when <see cref="Longitude"/> is missing or malformed. Parsed on
    /// the first access and cached until <see cref="Longitude"/> changes.
    /// </summary>
    public double? LongitudeDegrees
    {
        get
        {
            if (!_longitudeParsed)
            {
                _longitudeDegrees = ParseDegrees(_longitude, 'E', 'W', 180);
                _longitudeParsed = true;
            }

            return _longitudeDegrees;
        }
    }

    private static double? ParseDegrees(string? text, char positive, char negative, double limit)
    {
        if (text is null)
        {
            return null;
        }

        var span = text.AsSpan().Trim();
        if (span.Length < 2)
        {
            return null;
        }

        // ASCII only, since which other characters have one of the letters as upper case depends on the platform.
        var hemisphere = char.IsAsciiLetterLower(span[0]) ? (char)(span[0] - 'a' + 'A') : span[0];
        if (hemisphere != positive && hemisphere != negative)
        {
            return null;
        }

        // Digits and one decimal point only: no sign, exponent or white space. Parse accepts the symbols "NaN" and
        // "Infinity" whatever the styles, so a result that is not finite is rejected too.
        if (!double.TryParse(span[1..], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var degrees)
            || !double.IsFinite(degrees)
            || degrees > limit)
        {
            return null;
        }

        // S0 and W0 are zero, not negative zero.
        return hemisphere == negative && degrees != 0 ? -degrees : degrees;
    }
}
