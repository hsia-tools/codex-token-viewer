using System;
using System.IO;
using System.Text;

internal sealed class FileTail
{
    private readonly string path;
    private readonly int limit;
    private readonly bool fromStart;
    private long offset;

    public FileTail(string path, int limit = 4 * 1024 * 1024, bool fromStart = false)
    {
        this.path = path;
        this.limit = limit;
        this.fromStart = fromStart;
    }

    public void Read(Action<string> onLine, Action onTruncate = null)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long end = file.Length;
            if (end < offset)
            {
                offset = 0;
                if (onTruncate != null) onTruncate();
            }
            if (fromStart)
            {
                if (offset < end) ReadForward(file, end, onLine);
                return;
            }
            long start = Math.Max(offset, end - limit);
            if (start == end) return;
            bool skipHead = false;
            if (start > offset)
            {
                file.Position = start - 1;
                skipHead = file.ReadByte() != '\n';
            }
            file.Position = start;
            var bytes = new byte[(int)(end - start)];
            int length = 0;
            int read;
            while (length < bytes.Length && (read = file.Read(bytes, length, bytes.Length - length)) != 0) length += read;
            if (length == 0) return;

            // Only advance past complete lines. The other process may still be appending.
            int last = Array.LastIndexOf(bytes, (byte)'\n', length - 1, length);
            if (last < 0) return;
            int first = skipHead ? Array.IndexOf(bytes, (byte)'\n', 0, last + 1) + 1 : 0;
            using (var reader = new StringReader(Encoding.UTF8.GetString(bytes, first, last + 1 - first)))
            {
                string line;
                while ((line = reader.ReadLine()) != null) onLine(line);
            }
            offset = start + last + 1;
        }
    }

    private void ReadForward(FileStream file, long end, Action<string> onLine)
    {
        file.Position = offset;
        var buffer = new byte[64 * 1024];
        bool oversized = false;
        using (var line = new MemoryStream())
        {
            while (file.Position < end)
            {
                long block = file.Position;
                int count = file.Read(buffer, 0, (int)Math.Min(buffer.Length, end - block));
                if (count == 0) break;
                int start = 0;
                while (start < count)
                {
                    int newline = Array.IndexOf(buffer, (byte)'\n', start, count - start);
                    int length = (newline < 0 ? count : newline) - start;
                    oversized |= line.Length + length > limit;
                    if (!oversized) line.Write(buffer, start, length);
                    if (newline < 0) break;
                    if (!oversized)
                    {
                        var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
                        onLine(text.TrimEnd('\r'));
                    }
                    offset = block + newline + 1;
                    start = newline + 1;
                    line.SetLength(0);
                    oversized = false;
                }
            }
        }
    }
}
