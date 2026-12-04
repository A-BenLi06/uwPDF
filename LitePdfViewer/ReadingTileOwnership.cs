using System;
using System.Threading;

namespace LitePdfViewer
{
    // Windows has one primary tile for the app, shared by all reader views.
    internal sealed class ReadingTileOwnership
    {
        private readonly object ownerGate = new object();
        private object activeWindow;
        private object activeReader;
        private long generation;

        internal SemaphoreSlim UpdateGate { get; } = new SemaphoreSlim(1, 1);

        internal bool ActivateWindow(object window, object reader)
        {
            lock (ownerGate)
            {
                activeWindow = window;
                return SetReader(reader);
            }
        }

        internal bool SelectReader(object window, object reader)
        {
            lock (ownerGate)
                return ReferenceEquals(window, activeWindow) && SetReader(reader);
        }

        internal void CloseWindow(object window)
        {
            lock (ownerGate)
            {
                if (!ReferenceEquals(window, activeWindow)) return;
                activeWindow = null;
                SetReader(null);
            }
        }

        internal long GenerationFor(object reader)
        {
            lock (ownerGate)
                return reader != null && ReferenceEquals(reader, activeReader) ? generation : 0;
        }

        internal bool TryPublish(object reader, long expectedGeneration, Action publish)
        {
            lock (ownerGate)
            {
                if (reader == null || !ReferenceEquals(reader, activeReader) || generation != expectedGeneration) return false;
                publish();
                return true;
            }
        }

        private bool SetReader(object reader)
        {
            if (ReferenceEquals(activeReader, reader)) return false;
            activeReader = reader;
            generation++;
            return true;
        }
    }
}
