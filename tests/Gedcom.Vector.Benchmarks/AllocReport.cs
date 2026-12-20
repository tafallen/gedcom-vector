using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The <c>--alloc-report</c> mode (2.1 Plan 4): what a read allocates, by type, and what the strings of a read document
/// cost. Allocation by type comes from the runtime's GCAllocationTick events (one event for about every 100 KB
/// allocated, so the table is a sample; each type's share of the sampled bytes is scaled to the measured total per
/// read). The string walk follows every reference from one read document and counts a string as a duplicate when an
/// earlier reached string has equal text. Reflection is used here and nowhere in the library. The output holds type
/// names, field names, counts and sizes, never text from a file.
/// </summary>
internal static class AllocReport
{
    private const int WarmUpOperations = 10;
    private const int DefaultOperations = 200;
    private const int EventDelayMs = 500;
    private const int TypeRows = 25;
    private const int FieldRows = 20;

    public static int Run(string[] args)
    {
        var ops = DefaultOperations;
        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] == "--ops" && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0)
            {
                ops = n;
                i++;
            }
            else
            {
                Console.Error.WriteLine("Usage: --alloc-report [--ops N]");
                return 1;
            }
        }

        var files = new List<(string Name, byte[] Bytes)>
        {
            ("Benchmark file", BenchmarkData.CreateGedcom()),
            ("Large file", BenchmarkData.CreateGedcom(BenchmarkData.LargeScale)),
        };
        if (PrivateFileBenchmarks.IsConfigured)
        {
            files.Add(("Private file", PrivateFileBenchmarks.ReadBytes()));
        }

        foreach (var (name, bytes) in files)
        {
            Console.WriteLine($"## {name} ({bytes.Length.ToString("N0", CultureInfo.InvariantCulture)} B)");
            Console.WriteLine();
            ReportAllocation(bytes, ops);
            Console.WriteLine();
            ReportStrings(Parse(bytes));
            Console.WriteLine();
        }

        return 0;
    }

    private static GedcomDocument Parse(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var document = new GedcomImportAdapter().Parse(stream);
        GC.KeepAlive(document.Individuals.Count);
        return document;
    }

    private static void ReportAllocation(byte[] bytes, int ops)
    {
        for (var i = 0; i < WarmUpOperations; i++)
        {
            GC.KeepAlive(Parse(bytes));
        }

        using var listener = new AllocationListener();
        var before = GC.GetTotalAllocatedBytes(true);
        listener.Open();
        for (var i = 0; i < ops; i++)
        {
            GC.KeepAlive(Parse(bytes));
        }

        var total = GC.GetTotalAllocatedBytes(true) - before;
        Thread.Sleep(EventDelayMs);
        var byType = listener.Close();
        var sampled = byType.Values.Sum();
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Format(inv, "Allocated per read: {0:N0} B; sampled {1:N0} B over {2} reads", total / ops, sampled, ops));
        Console.WriteLine();
        Console.WriteLine("| Type | Share | Bytes/read (est.) |");
        Console.WriteLine("|---|---|---|");
        foreach (var (type, amount) in byType.OrderByDescending(p => p.Value).Take(TypeRows))
        {
            Console.WriteLine(string.Format(inv, "| {0} | {1:0.0}% | {2:N0} |", type, 100.0 * amount / sampled, (double)amount / sampled * total / ops));
        }
    }

    private static void ReportStrings(object root)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var texts = new HashSet<string>(StringComparer.Ordinal);
        var byField = new Dictionary<string, (long Count, long Bytes, long DupCount, long DupBytes)>();
        long count = 0, bytes = 0, dupCount = 0, dupBytes = 0;
        var stack = new Stack<(object Obj, string Field)>();
        stack.Push((root, "root"));
        while (stack.Count > 0)
        {
            var (obj, field) = stack.Pop();
            if (!seen.Add(obj))
            {
                continue;
            }

            if (obj is string text)
            {
                // Object header and length (22 bytes with the terminator), two bytes a character, rounded to 8.
                var size = (22 + (2L * text.Length) + 7) / 8 * 8;
                var duplicate = !texts.Add(text);
                count++;
                bytes += size;
                if (duplicate)
                {
                    dupCount++;
                    dupBytes += size;
                }

                byField.TryGetValue(field, out var f);
                byField[field] = (f.Count + 1, f.Bytes + size, f.DupCount + (duplicate ? 1 : 0), f.DupBytes + (duplicate ? size : 0));
                continue;
            }

            var type = obj.GetType();
            if (type.IsPrimitive || type.IsEnum || obj is Type || obj is Delegate || type.Namespace?.StartsWith("System.Reflection", StringComparison.Ordinal) == true)
            {
                continue;
            }

            if (type.IsArray)
            {
                foreach (var element in (Array)obj)
                {
                    if (element is not null && !element.GetType().IsValueType)
                    {
                        stack.Push((element, field + "[]"));
                    }
                }

                continue;
            }

            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
            {
                foreach (var fieldInfo in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (fieldInfo.FieldType.IsValueType && !fieldInfo.FieldType.IsGenericType)
                    {
                        continue;
                    }

                    var value = fieldInfo.GetValue(obj);
                    if (value is null)
                    {
                        continue;
                    }

                    var name = type.IsGenericType && type.Name.StartsWith("List", StringComparison.Ordinal) ? field : $"{t.Name}.{fieldInfo.Name}";
                    if (value.GetType().IsValueType)
                    {
                        // A struct (a generic one, such as a nullable or an array segment): follow its reference fields.
                        foreach (var inner in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        {
                            if (inner.GetValue(value) is { } innerValue && !innerValue.GetType().IsValueType)
                            {
                                stack.Push((innerValue, name + "." + inner.Name));
                            }
                        }

                        continue;
                    }

                    stack.Push((value, name));
                }
            }
        }

        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Format(
            inv,
            "Strings reachable from the document: {0:N0}, {1:N0} B; duplicate text: {2:N0}, {3:N0} B ({4:0.0}%)",
            count,
            bytes,
            dupCount,
            dupBytes,
            100.0 * dupBytes / Math.Max(1, bytes)));
        Console.WriteLine();
        Console.WriteLine("| Field | Strings | Bytes | Duplicates | Duplicate bytes |");
        Console.WriteLine("|---|---|---|---|---|");
        foreach (var (field, v) in byField.OrderByDescending(p => p.Value.DupBytes).Take(FieldRows))
        {
            Console.WriteLine(string.Format(inv, "| {0} | {1:N0} | {2:N0} | {3:N0} | {4:N0} |", field, v.Count, v.Bytes, v.DupCount, v.DupBytes));
        }
    }

    // Sums the bytes of the GCAllocationTick events by type name while open.
    private sealed class AllocationListener : EventListener
    {
        private const EventKeywords GcKeyword = (EventKeywords)0x1;
        private readonly object _gate = new();
        private readonly Dictionary<string, long> _byType = new(StringComparer.Ordinal);
        private bool _open;

        public void Open()
        {
            lock (_gate)
            {
                _byType.Clear();
                _open = true;
            }
        }

        public Dictionary<string, long> Close()
        {
            lock (_gate)
            {
                _open = false;
                return new Dictionary<string, long>(_byType, StringComparer.Ordinal);
            }
        }

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Microsoft-Windows-DotNETRuntime")
            {
                EnableEvents(eventSource, EventLevel.Verbose, GcKeyword);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            if (eventData.EventName is null || !eventData.EventName.StartsWith("GCAllocationTick", StringComparison.Ordinal) || eventData.PayloadNames is null || eventData.Payload is null)
            {
                return;
            }

            var typeIndex = eventData.PayloadNames.IndexOf("TypeName");
            var amountIndex = eventData.PayloadNames.IndexOf("AllocationAmount64");
            if (typeIndex < 0 || amountIndex < 0 || eventData.Payload[typeIndex] is not string type || eventData.Payload[amountIndex] is not { } amount)
            {
                return;
            }

            var bytes = Convert.ToInt64(amount, CultureInfo.InvariantCulture);
            lock (_gate)
            {
                if (_open)
                {
                    _byType[type] = _byType.GetValueOrDefault(type) + bytes;
                }
            }
        }
    }
}
