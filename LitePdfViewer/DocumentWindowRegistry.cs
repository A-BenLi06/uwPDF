using System;
using System.Collections.Generic;

namespace LitePdfViewer
{
    internal sealed class DocumentWindowRegistry
    {
        private readonly Dictionary<string, object> owners = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        internal bool TryOpen(string key, object owner)
        {
            lock (owners)
            {
                object existing;
                if (owners.TryGetValue(key, out existing)) return ReferenceEquals(existing, owner);
                owners.Add(key, owner);
                return true;
            }
        }

        internal bool Transfer(string key, object from, object to)
        {
            lock (owners)
            {
                object owner;
                if (!owners.TryGetValue(key, out owner) || !ReferenceEquals(owner, from)) return false;
                owners[key] = to;
                return true;
            }
        }

        internal bool IsOpen(string key)
        {
            lock (owners) return owners.ContainsKey(key);
        }

        internal void Close(string key, object owner)
        {
            if (key == null) return;
            lock (owners)
            {
                object existing;
                if (owners.TryGetValue(key, out existing) && ReferenceEquals(existing, owner)) owners.Remove(key);
            }
        }
    }
}
