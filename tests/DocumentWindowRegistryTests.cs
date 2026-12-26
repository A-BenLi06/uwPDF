using System;
using System.Threading;
using System.Threading.Tasks;

namespace LitePdfViewer
{
    internal static class DocumentWindowRegistryTests
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Main()
        {
            var registry = new DocumentWindowRegistry();
            var first = new object();
            var second = new object();
            const string samePdf = "C:/Documents/report.pdf";
            Assert(registry.TryOpen(samePdf, first), "First reader could not claim its document.");
            Assert(registry.TryOpen("c:/documents/REPORT.pdf", first), "The same reader lost its ownership.");
            Assert(!registry.TryOpen("c:/documents/REPORT.pdf", second), "Path case allowed two writers.");
            registry.Close(samePdf, second);
            Assert(registry.IsOpen(samePdf), "A different window released a document it did not own.");
            Assert(registry.TryOpen("C:/Documents/another.pdf", second), "Independent documents interfered.");
            registry.Close(samePdf, first);
            Assert(registry.TryOpen(samePdf, second), "Closing the original reader did not release the file.");

            Assert(!registry.Transfer(samePdf, first, second), "A stale source transferred another reader.");
            Assert(registry.Transfer(samePdf, second, first), "Transfer did not preserve ownership.");
            registry.Close(samePdf, second);
            Assert(!registry.TryOpen(samePdf, second), "Source cleanup released the new owner.");

            var ready = new ManualResetEventSlim();
            int acquired = 0;
            Func<Task> openCompeting = () => Task.Run(() =>
            {
                ready.Wait();
                if (registry.TryOpen("C:/Documents/competing.pdf", new object()))
                    Interlocked.Increment(ref acquired);
            });
            var a = openCompeting();
            var b = openCompeting();
            ready.Set();
            Task.WaitAll(a, b);
            Assert(acquired == 1, "Concurrent open allowed more than one reader to own the same document.");
            Console.WriteLine("PASS: window document ownership rejects concurrent writes and releases only the closing owner's file.");
        }
    }
}
