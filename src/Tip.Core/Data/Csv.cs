using System.Globalization;
using System.Text;

namespace Tip.Core.Data;

public static class Csv
{
    /// <summary>
    /// Writes UTF-8 with a BOM so that Excel shows every letter correctly, and the list separator of the region
    /// (a semicolon in Azerbaijan) so that Excel splits the columns.
    /// </summary>
    public static void Write(Stream stream, IEnumerable<IReadOnlyList<string>> rows)
    {
        var separator = CultureInfo.CurrentCulture.TextInfo.ListSeparator == ";" ? ';' : ',';
        using var w = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true) { NewLine = "\r\n" };
        foreach (var row in rows) w.WriteLine(string.Join(separator, row.Select(Escape)));
    }

    private static string Escape(string cell)
    {
        // Excel runs cells that start with these characters as formulas.
        if (cell.Length > 0 && cell[0] is '=' or '+' or '-' or '@' or '\t' or '\r') cell = "'" + cell;
        return cell.AsSpan().IndexOfAny("\",;\r\n") >= 0 ? $"\"{cell.Replace("\"", "\"\"")}\"" : cell;
    }

    public static IEnumerable<string[]> Read(TextReader reader)
    {
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false, any = false;
        int c;
        while ((c = reader.Read()) >= 0)
        {
            any = true;
            if (quoted)
            {
                if (c != '"') cell.Append((char)c);
                else if (reader.Peek() == '"') { reader.Read(); cell.Append('"'); }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString());
                yield return [.. row];
                row.Clear();
                cell.Clear();
                any = false;
            }
            else if (c != '\r') cell.Append((char)c);
        }
        if (any) { row.Add(cell.ToString()); yield return [.. row]; }
    }
}
