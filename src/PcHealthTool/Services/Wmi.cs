using System.Management;

namespace PcHealthTool.Services;

public static class Wmi
{
    public const string Cimv2 = @"root\cimv2";
    public const string WmiRoot = @"root\wmi";
    public const string StandardCimv2 = @"root\StandardCimv2";
    public const string Storage = @"root\Microsoft\Windows\Storage";

    public static List<ManagementObject> Query(string scope, string wql)
    {
        using var searcher = new ManagementObjectSearcher(scope, wql);
        return searcher.Get().Cast<ManagementObject>().ToList();
    }

    public static T? Get<T>(ManagementBaseObject obj, string property)
    {
        try
        {
            var value = obj[property];
            if (value is null) return default;
            if (value is T t) return t;
            return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
        }
        catch
        {
            return default;
        }
    }

    public static string Str(ManagementBaseObject obj, string property) => Get<object>(obj, property)?.ToString() ?? "";

    public static DateTime? Date(ManagementBaseObject obj, string property)
    {
        var raw = Str(obj, property);
        if (string.IsNullOrEmpty(raw)) return null;
        try { return ManagementDateTimeConverter.ToDateTime(raw); }
        catch { return null; }
    }

    public static string Escape(string value) => value.Replace("\\", "\\\\").Replace("'", "\\'");
}
