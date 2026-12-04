using System;
using System.Threading;

namespace LitePdfViewer
{
    // Windows has one primary tile for the app, shared by all reader views.
    internal sealed class ReadingTileOwnership
    {
        private readonly object ownerGate = new object();
        private object activeReader;
        private long generation;

        internal SemaphoreSlim UpdateGate { get; } = new SemaphoreSlim(1, 1);

        internal bool ActivateWindow(object reader)
        {
            lock (ownerGate)
                return SetReader(reader);
        }

        internal void CloseWindow(object reader)
        {
            lock (ownerGate)
            {
                if (ReferenceEquals(reader, activeReader)) SetReader(null);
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
