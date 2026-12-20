using System.Globalization;
using System.Net;
using System.Text;
using Tip.App.ViewModels;
using Tip.Core.Monitoring;
using Tip.Core.Net;
using Tip.Core.Topology;

namespace Tip.App.Services;

/// <summary>One HTML file with the map and every device, to print or to hand over. It loads nothing from the internet.</summary>
public static class SiteReport
{
    private const string Style = """
        body{font:14px/1.45 "Segoe UI",system-ui,sans-serif;color:#141824;background:#fff;margin:32px auto;max-width:1200px;padding:0 24px}
        h1{font-size:26px;margin:0}h2{font-size:17px;margin:32px 0 8px}p{color:#4b5060;margin:4px 0}
        table{border-collapse:collapse;width:100%}th,td{text-align:left;vertical-align:top;padding:6px 10px 6px 0;border-bottom:1px solid #ded4bc}
        th{color:#4b5060;font-weight:600}td.n{font-variant-numeric:tabular-nums;white-space:nowrap}.up{color:#116b36}.down{color:#b82028;font-weight:600}
        svg{width:100%;height:auto;max-height:900px;border:1px solid #ded4bc;border-radius:8px}
        @media print{body{margin:0;max-width:none;padding:0}tr,svg{break-inside:avoid}}@page{size:A4 landscape;margin:12mm}
        """;

    public static void Write(MainViewModel main, Stream stream)
    {
        var rows = main.Devices.Rows;
        var b = new StringBuilder("<!DOCTYPE html>\n<html lang=\"").Append(L.Current).Append("\"><head><meta charset=\"utf-8\"><title>")
            .Append(Text(L.T("Report.Title"))).Append("</title><style>").Append(Style).Append("</style></head><body>\n");
        Tag("h1", L.T("Report.Title"));
        Tag("p", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        Tag("p", L.F("Report.Summary", rows.Count, rows.Count(r => r.Status == DeviceStatus.Online), rows.Count(r => r.Status == DeviceStatus.Offline)));

        var map = new MapLayout(main.Map.Network, new HashSet<long>());
        if (map.Nodes.Any(n => n.Line.Length > 0))
        {
            Tag("h2", L.T("Nav.Map"));
            Draw(b, main.Map, map);
        }
        foreach (var group in rows.GroupBy(r => r.Group).OrderBy(g => g.Key.Length == 0).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
        {
            Tag("h2", group.Key.Length > 0 ? group.Key : L.T("Nav.Devices"));
            b.Append("<table><thead><tr>");
            foreach (var key in new[] { "Col.Ip", "Col.Name", "Col.Product", "Col.Mac", "Map.Uplink", "Col.Location", "Col.Note", "Col.Status" }) Tag("th", L.T(key));
            b.Append("</tr></thead><tbody>\n");
            foreach (var r in group.OrderBy(r => Ipv4.TryParse(r.Ip, out var ip) ? ip : 0))
            {
                b.Append("<tr><td class=\"n\">").Append(Text(r.Ip)).Append("</td>");
                Tag("td", r.Name);
                Tag("td", r.Product);
                b.Append("<td class=\"n\">").Append(Text(r.Mac)).Append("</td>");
                foreach (var t in new[] { r.Uplink, r.Location, r.Note }) Tag("td", t);
                b.Append(r.Status switch { DeviceStatus.Online => "<td class=\"n up\">", DeviceStatus.Offline => "<td class=\"n down\">", _ => "<td class=\"n\">" }).Append(Text(r.StatusText)).Append("</td></tr>\n");
            }
            b.Append("</tbody></table>\n");
        }
        stream.Write(Encoding.UTF8.GetBytes(b.Append("</body></html>\n").ToString()));

        void Tag(string tag, string text) => b.Append('<').Append(tag).Append('>').Append(Text(text)).Append("</").Append(tag).Append('>');
    }

    private static string Text(string text) => WebUtility.HtmlEncode(text);

    private static void Draw(StringBuilder b, MapViewModel map, MapLayout layout)
    {
        const int space = 20, longest = 25;
        var connected = layout.Nodes.Where(n => n.Y < layout.LooseTop || !layout.HasLoose).ToList(); // the others are in the tables
        var (width, height) = (connected.Max(n => n.X) + MapLayout.Width + 2 * space, connected.Max(n => n.Y) + MapLayout.Height + 2 * space);
        b.Append(CultureInfo.InvariantCulture, $"<svg style=\"max-width:{width:0}px\" viewBox=\"{-space} {-space} {width:0.#} {height:0.#}\" font-family=\"Segoe UI,system-ui,sans-serif\">\n");
        foreach (var n in connected.Where(n => n.Line.Length > 0))
            b.Append("<polyline fill=\"none\" stroke=\"#8c8470\" stroke-width=\"1.5\" points=\"").AppendJoin(' ', n.Line.Select(v => v.ToString("0.#", CultureInfo.InvariantCulture))).Append("\"/>");
        foreach (var n in connected)
        {
            var label = map.LabelOf(n.Node.Id);
            var below = string.Join(" · ", new[] { label.IsHub ? L.T("Hub.NoIp") : map.Main.Devices.Find(n.Node.Id)?.Ip ?? "", label.Port.Length > 0 ? L.F("Map.Port", label.Port) : "" }.Where(t => t.Length > 0));
            var edge = label.State switch { MapState.Offline => "#b82028", _ when NetworkMap.IsNetworkGear(label.Kind) => "#0118d8", _ => "#ded4bc" };
            b.Append(CultureInfo.InvariantCulture, $"<rect x=\"{n.X:0.#}\" y=\"{n.Y:0.#}\" width=\"{MapLayout.Width}\" height=\"{MapLayout.Height}\" rx=\"8\" fill=\"#fff\" stroke=\"{edge}\" stroke-width=\"1.5\"/>")
                .Append(CultureInfo.InvariantCulture, $"<text x=\"{n.X + 12:0.#}\" y=\"{n.Y + 25:0.#}\" font-size=\"13\" font-weight=\"600\" fill=\"#141824\">{Text(Short(label.Title))}</text>")
                .Append(CultureInfo.InvariantCulture, $"<text x=\"{n.X + 12:0.#}\" y=\"{n.Y + 43:0.#}\" font-size=\"11\" fill=\"#4b5060\">{Text(below)}</text>\n");
        }
        b.Append("</svg>\n");
        static string Short(string t) => t.Length > longest ? t[..(longest - 1)] + "…" : t;
    }
}
