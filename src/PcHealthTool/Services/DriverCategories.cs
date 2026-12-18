namespace PcHealthTool.Services;

/// <summary>Maps Windows device setup classes (Win32_PnPSignedDriver.DeviceClass) to friendly categories.</summary>
public static class DriverCategories
{
    public const string Other = "Other";

    // Order here is the order of the filter chips.
    public static readonly (string Category, string[] Classes)[] Map =
    [
        ("Sound & audio", ["MEDIA", "AUDIOENDPOINT", "AUDIOPROCESSINGOBJECT"]),
        ("Display & graphics", ["DISPLAY", "MONITOR"]),
        ("Network", ["NET", "NETSERVICE", "NETTRANS", "NETCLIENT"]),
        ("Bluetooth", ["BLUETOOTH", "BTHLEDEVICE"]),
        ("Input & peripherals", ["KEYBOARD", "MOUSE", "HIDCLASS", "SENSOR"]),
        ("USB & ports", ["USB", "USBDEVICE", "PORTS", "MULTIPORTSERIAL", "UCM"]),
        ("Storage", ["DISKDRIVE", "HDC", "SCSIADAPTER", "VOLUME", "VOLUMESNAPSHOT", "CDROM", "SDHOST", "STORAGEVOLUME", "FLOPPYDISK"]),
        ("Camera & imaging", ["CAMERA", "IMAGE"]),
        ("Printers & scanners", ["PRINTER", "PRINTQUEUE", "WSDPRINTDEVICE"]),
        ("Battery & power", ["BATTERY"]),
        ("Security & sign-in", ["BIOMETRIC", "SECURITYDEVICES", "SMARTCARDREADER", "SMARTCARD", "SMARTCARDFILTER"]),
        ("System & chipset", ["SYSTEM", "PROCESSOR", "COMPUTER", "FIRMWARE"]),
        ("Software components", ["SOFTWARECOMPONENT", "SOFTWAREDEVICE", "EXTENSION"]),
    ];

    private static readonly Dictionary<string, string> ByClass =
        Map.SelectMany(m => m.Classes.Select(c => (c, m.Category))).ToDictionary(x => x.c, x => x.Category, StringComparer.OrdinalIgnoreCase);

    public static string For(string deviceClass) =>
        ByClass.TryGetValue(deviceClass ?? "", out var category) ? category : Other;

    /// <summary>All categories in display order, including "Other". These English names are filter keys; translate with L.T only for display.</summary>
    public static IEnumerable<string> Ordered => Map.Select(m => m.Category).Append(Other);
}
