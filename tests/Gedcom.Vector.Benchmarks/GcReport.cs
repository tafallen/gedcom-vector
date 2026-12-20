using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.IO;
using System.Threading;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The <c>--gc-report</c> mode (2.1 Plan 1): garbage collection pause time and bytes promoted per operation, which
/// BenchmarkDotNet has no column for, beside time, allocation and collections per 1,000 operations, and the peak heap (the largest heap size sampled after an operation). Not a benchmark: one
/// process, a fixed count of operations after a warm-up, no statistics. Promoted bytes come from the runtime's
/// GCHeapStats events; when fewer events arrive than collections happened, the figure is reported as incomplete rather
/// than as a sum over some of them. The private file gets a row only when its variable is set, and the row shows only
/// numbers.
/// </summary>
internal static class GcReport
{
    private const int WarmUpOperations = 20;
    private const int DefaultOperations = 200;
    private const int EventDelayMs = 500;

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
                Console.Error.WriteLine("Usage: --gc-report [--ops N]");
                return 1;
            }
        }

        var bytes = BenchmarkData.CreateGedcom();
        var adapter = new GedcomImportAdapter(
            NullLogger<GedcomImportAdapter>.Instance,
            Options.Create(new GedcomImportOptions { MaxFileSizeBytes = 10_000_000 }));
        var workloads = new List<(string Name, Func<object> Operation, bool IsRead)>
        {
            ("ReadDocument", () => ReadDocument(bytes), true),
            ("ParseAdapter", () =>
            {
                using var stream = new MemoryStream(bytes);
                return adapter.Parse(stream);
            }, true),
            ("RoundTrip", () => GedcomDocumentWriter.WriteToString(ReadDocument(bytes), null, out _), false),
        };
        var largeBytes = BenchmarkData.CreateGedcom(BenchmarkData.LargeScale);
        workloads.Add(("ReadLargeDocument", () => ReadDocument(largeBytes, 0), true));
        if (PrivateFileBenchmarks.IsConfigured)
        {
            var privateBytes = PrivateFileBenchmarks.ReadBytes();
            workloads.Add(("ReadPrivateFile", () => ReadDocument(privateBytes), true));
        }

        Console.WriteLine("| Workload | Ops | Time/op | Alloc/op | GCs/1k ops (0/1/2) | Pause/op | Pause share | Promoted/op | Peak heap | Held |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
        using var listener = new GcEventListener();
        foreach (var (name, operation, isRead) in workloads)
        {
            Console.WriteLine(Measure(name, operation, isRead, ops, listener));
        }

        return 0;
    }

    private static Gedcom.Vector.Model.GedcomDocument ReadDocument(byte[] bytes, int maxDegreeOfParallelism = 1)
    {
        using var stream = new MemoryStream(bytes);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism }).Document;
    }

    private static string Measure(string name, Func<object> operation, bool isRead, int ops, GcEventListener listener)
    {
        for (var i = 0; i < WarmUpOperations; i++)
        {
            GC.KeepAlive(operation());
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        // The events of the collections above arrive late; let them land while the listener is closed.
        Thread.Sleep(EventDelayMs);

        var gen = new int[3];
        for (var g = 0; g < 3; g++)
        {
            gen[g] = GC.CollectionCount(g);
        }

        var allocated = GC.GetTotalAllocatedBytes(true);
        var pause = GC.GetTotalPauseDuration();
        listener.Open();
        var clock = Stopwatch.StartNew();
        var peak = 0L;
        for (var i = 0; i < ops; i++)
        {
            GC.KeepAlive(operation());
            peak = Math.Max(peak, Math.Max(GC.GetGCMemoryInfo(GCKind.Any).HeapSizeBytes, GC.GetTotalMemory(false)));
        }

        clock.Stop();
        var pauseDelta = GC.GetTotalPauseDuration() - pause;
        var allocatedDelta = GC.GetTotalAllocatedBytes(true) - allocated;
        for (var g = 0; g < 3; g++)
        {
            gen[g] = GC.CollectionCount(g) - gen[g];
        }

        // The listener's events arrive on another thread; give them time, then stop counting.
        Thread.Sleep(EventDelayMs);
        var (events, promoted) = listener.Close();

        var held = isRead ? string.Format(CultureInfo.InvariantCulture, "{0:N0} B", MeasureHeld(operation)) : "n/a";
        var inv = CultureInfo.InvariantCulture;
        var perThousand = string.Join('/', Array.ConvertAll(gen, c => (c * 1000.0 / ops).ToString("0.##", inv)));
        var promotedText = events == gen[0]
            ? string.Format(inv, "{0:N0} B", (double)promoted / ops)
            : string.Format(inv, "incomplete ({0} of {1} GCs)", events, gen[0]);
        return string.Format(
            inv,
            "| {0} | {1} | {2:0.000} ms | {3:N0} B | {4} | {5:0.000} ms | {6:0.0}% | {7} | {8:N0} B | {9} |",
            name,
            ops,
            clock.Elapsed.TotalMilliseconds / ops,
            allocatedDelta / ops,
            perThousand,
            pauseDelta.TotalMilliseconds / ops,
            pauseDelta.TotalMilliseconds * 100.0 / clock.Elapsed.TotalMilliseconds,
            promotedText,
            peak,
            held);
    }

    // The bytes a read document keeps alive: the heap after a full collection with the document alive, minus the heap
    // after a full collection without it.
    private static long MeasureHeld(Func<object> operation)
    {
        CollectFully();
        var without = GC.GetTotalMemory(true);
        var document = operation();
        CollectFully();
        var with = GC.GetTotalMemory(true);
        GC.KeepAlive(document);
        return with - without;
    }

    private static void CollectFully()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    // Counts the GCHeapStats events raised while open, and sums the bytes promoted out of gen 0 and gen 1.
    private sealed class GcEventListener : EventListener
    {
        private const EventKeywords GcKeyword = (EventKeywords)0x1;
        private readonly object _gate = new();
        private bool _open;
        private int _events;
        private ulong _promoted;

        public void Open()
        {
            lock (_gate)
            {
                _open = true;
                _events = 0;
                _promoted = 0;
            }
        }

        public (int Events, ulong Promoted) Close()
        {
            lock (_gate)
            {
                _open = false;
                return (_events, _promoted);
            }
        }

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Microsoft-Windows-DotNETRuntime")
            {
                EnableEvents(eventSource, EventLevel.Informational, GcKeyword);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            if (eventData.EventName is null || !eventData.EventName.StartsWith("GCHeapStats", StringComparison.Ordinal) || eventData.PayloadNames is null || eventData.Payload is null)
            {
                return;
            }

            var promoted = Read(eventData, "TotalPromotedSize0") + Read(eventData, "TotalPromotedSize1");
            lock (_gate)
            {
                if (_open)
                {
                    _events++;
                    _promoted += promoted;
                }
            }
        }

        private static ulong Read(EventWrittenEventArgs eventData, string field)
        {
            var index = eventData.PayloadNames!.IndexOf(field);
            return index >= 0 && eventData.Payload![index] is { } value ? Convert.ToUInt64(value, CultureInfo.InvariantCulture) : 0;
        }
    }
}
