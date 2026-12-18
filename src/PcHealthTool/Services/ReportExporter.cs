using System.Net;
using System.Text;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public static class ReportExporter
{
    public static string BuildHtml(IEnumerable<Finding> findings, DateTime generated)
    {
        var sb = new StringBuilder();
        sb.Append($"<!DOCTYPE html><html lang=\"{(L.IsChinese ? "zh-CN" : "en")}\"><head><meta charset=\"utf-8\"><title>{Enc(L.T("PC Health Report"))}</title>");
        sb.Append("""
            <style>
            body{font-family:Segoe UI,Arial,sans-serif;margin:32px;background:#f5f5f5;color:#222}
            h1{margin-bottom:4px} h2{margin-top:28px;border-bottom:1px solid #ccc;padding-bottom:4px}
            .card{background:#fff;border-left:6px solid #999;border-radius:4px;padding:12px 16px;margin:10px 0;box-shadow:0 1px 2px rgba(0,0,0,.08)}
            .sev{font-weight:600;font-size:12px} .title{font-size:16px;font-weight:600;margin:4px 0}
            .detail{white-space:pre-wrap;color:#444} ol{margin:6px 0} .risk{font-size:12px;color:#666}
            </style></head><body>
            """);
        var subtitle = L.F("{0} · generated {1:yyyy-MM-dd HH:mm} · report only — nothing was changed by this report.", Environment.MachineName, generated);
        sb.Append($"<h1>{Enc(L.T("PC Health Report"))}</h1><div>{Enc(subtitle)}</div>");

        foreach (var group in findings.GroupBy(f => f.Category))
        {
            sb.Append($"<h2>{Enc(group.Key)}</h2>");
            foreach (var f in group.OrderByDescending(f => f.Severity))
            {
                sb.Append($"<div class=\"card\" style=\"border-left-color:{f.SeverityColor}\">");
                sb.Append($"<div class=\"sev\" style=\"color:{f.SeverityColor}\">{Enc(SeverityLabel(f.Severity))}</div>");
                sb.Append($"<div class=\"title\">{Enc(f.Title)}</div>");
                if (f.HasDetail) sb.Append($"<div class=\"detail\">{Enc(f.Detail)}</div>");
                if (f.HasFixSteps)
                {
                    sb.Append($"<div><b>{Enc(L.T("How to fix:"))}</b><ol>");
                    foreach (var step in f.FixSteps) sb.Append($"<li>{Enc(step)}</li>");
                    sb.Append($"</ol><div class=\"risk\">{Enc(f.FixRiskText)}</div></div>");
                }
                sb.Append("</div>");
            }
        }
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static string SeverityLabel(Severity s) => s switch
    {
        Severity.Critical => L.T("CRITICAL"),
        Severity.Warning => L.T("WARNING"),
        Severity.Info => L.T("INFO"),
        _ => L.T("OK"),
    };

    private static string Enc(string s) => WebUtility.HtmlEncode(s);
}
