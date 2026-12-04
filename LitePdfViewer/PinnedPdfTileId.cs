using System;

namespace LitePdfViewer
{
    internal static class PinnedPdfTileId
    {
        private const string Prefix = "uwpdf-document-";
        private const int GuidLength = 32;

        public static string Create()
        {
            return Prefix + Guid.NewGuid().ToString("N");
        }

        public static bool IsDocumentTile(string value)
        {
            Guid id;
            return value != null && value.Length == Prefix.Length + GuidLength &&
                value.StartsWith(Prefix, StringComparison.Ordinal) &&
                Guid.TryParseExact(value.Substring(Prefix.Length), "N", out id) && id != Guid.Empty;
        }

        public static bool IsActivation(string arguments, string tileId)
        {
            return IsDocumentTile(tileId) && string.Equals(arguments, tileId, StringComparison.Ordinal);
        }
    }
}
