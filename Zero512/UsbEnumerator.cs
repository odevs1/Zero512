using System.Runtime.InteropServices;

namespace Zero512;

// One USB interface and the details we found about it.
public sealed record UsbInterfaceInfo(
    string Name,
    string Manufacturer,
    string Vid,
    string Pid,
    string DevicePath);

public static class UsbEnumerator
{
    // Windows uses this GUID to identify USB device interfaces.
    private static readonly Guid UsbDeviceGuid = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");

    // These flags ask Windows for interfaces belonging to devices that are currently connected.
    private const int DigcfPresent = 0x02;
    private const int DigcfDeviceInterface = 0x10;

    // Property codes used by Windows to look up information shown in Device Manager.
    private const uint SpdrpDeviceDesc = 0x00000000;   // Device description (e.g. "USB Input Device")
    private const uint SpdrpMfg = 0x0000000B;          // Manufacturer (e.g. "Logitech")
    private const uint SpdrpFriendlyName = 0x0000000C; // Friendly name (if available)

    // These structs must have the same field layout as the matching Windows structs.
    // The Windows API fills them in when we ask it to find a device.
    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int cbSize;                 // Size of this struct, required by the Windows API.
        public Guid InterfaceClassGuid;    // Type of interface this device supports.
        public int Flags;                  // Windows-provided information about the interface.
        public IntPtr Reserved;            // Kept for Windows; callers should not use it.
    }

    // Holds information about the device so we can request its name and manufacturer.
    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public int cbSize;              // Size of this struct, required by the Windows API.
        public Guid ClassGuid;          // Windows device category.
        public uint DevInst;            // Windows' internal ID for this device.
        public IntPtr Reserved;         // Kept for Windows; callers should not use it.
    }

    // DllImport lets C# call a function from a Windows DLL. These declarations describe
    // the Windows SetupAPI functions used below and the types of their arguments.
    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid,
        uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData,
        IntPtr deviceInterfaceDetailData, int deviceInterfaceDetailDataSize,
        out int requiredSize, ref SpDevInfoData deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, uint property,
        out uint propertyRegDataType, IntPtr propertyBuffer, int propertyBufferSize,
        out int requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    // Find connected USB interfaces and return their details as a list.
    public static List<UsbInterfaceInfo> GetUsbInterfaces()
    {
        var devices = new List<UsbInterfaceInfo>();

        // Make a local copy because the Windows function expects the GUID by reference.
        Guid guid = UsbDeviceGuid;

        // Ask Windows for a collection (a handle) describing matching USB interfaces.
        IntPtr deviceInfoSet = SetupDiGetClassDevs(
            ref guid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);

        try
        {
            // Windows needs the size of each struct before it fills the struct in.
            var interfaceData = new SpDeviceInterfaceData
            {
                cbSize = Marshal.SizeOf<SpDeviceInterfaceData>()
            };

            var devInfoData = new SpDevInfoData
            {
                cbSize = Marshal.SizeOf<SpDevInfoData>()
            };

            // Device interfaces are returned one at a time, starting with index 0.
            uint index = 0;
            while (SetupDiEnumDeviceInterfaces(deviceInfoSet, IntPtr.Zero, ref guid, index, ref interfaceData))
            {
                // First call tells us how much unmanaged memory the detail data needs.
                // The call normally returns false here because the buffer is not supplied yet.
                SetupDiGetDeviceInterfaceDetail(
                    deviceInfoSet, ref interfaceData, IntPtr.Zero, 0, out int requiredSize, ref devInfoData);

                // Windows writes the details into this memory, so C# must allocate it first.
                IntPtr detailBuffer = Marshal.AllocHGlobal(requiredSize);

                try
                {
                    // The detail struct begins with its size. Windows expects a different
                    // value depending on whether this program is 32-bit or 64-bit.
                    Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(
                        deviceInfoSet, ref interfaceData, detailBuffer, requiredSize, out _, ref devInfoData))
                    {
                        // The device path is stored just after the size at the start of the buffer.
                        string devicePath = Marshal.PtrToStringAuto(detailBuffer + 4) ?? "";

                        // Use the device info Windows just filled in to get readable labels.
                        string? friendlyName = GetDeviceProperty(deviceInfoSet, ref devInfoData, SpdrpFriendlyName);
                        string? description = GetDeviceProperty(deviceInfoSet, ref devInfoData, SpdrpDeviceDesc);
                        string? manufacturer = GetDeviceProperty(deviceInfoSet, ref devInfoData, SpdrpMfg);

                        // VID and PID are USB vendor/product IDs embedded in the device path.
                        (string vid, string pid) = ParseVidPid(devicePath);

                        // Save this device in the list instead of printing it immediately.
                        devices.Add(new UsbInterfaceInfo(
                            friendlyName ?? description ?? "Unknown Device",
                            manufacturer ?? "Unknown",
                            vid,
                            pid,
                            devicePath));
                    }
                }
                finally
                {
                    // AllocHGlobal memory is outside C#'s normal garbage collection.
                    Marshal.FreeHGlobal(detailBuffer);
                }

                index++;
            }
        }
        finally
        {
            // Release the Windows handle even if an error occurs while listing devices.
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }

        return devices;
    }

    // Print the devices returned by GetUsbInterfaces.
    public static void ListUsbInterfaces()
    {
        List<UsbInterfaceInfo> devices = GetUsbInterfaces();
        for (int index = 0; index < devices.Count; index++)
        {
            UsbInterfaceInfo device = devices[index];
            Console.WriteLine($"[{index}] {device.Name}");
            Console.WriteLine($"    Manufacturer : {device.Manufacturer}");
            Console.WriteLine($"    VID / PID    : {device.Vid} / {device.Pid}");
            Console.WriteLine($"    Raw Path     : {device.DevicePath}\n");
        }
    }

    // Read one text property (such as manufacturer) from Windows for a device.
    private static string? GetDeviceProperty(IntPtr deviceInfoSet, ref SpDevInfoData devInfoData, uint property)
    {
        // First ask Windows how large a buffer is needed for this property.
        SetupDiGetDeviceRegistryProperty(
            deviceInfoSet, ref devInfoData, property, out _, IntPtr.Zero, 0, out int requiredSize);

        // A missing property has no data to read.
        if (requiredSize <= 0) return null;

        // Allocate enough unmanaged memory, then ask Windows to copy the text into it.
        IntPtr buffer = Marshal.AllocHGlobal(requiredSize);
        try
        {
            if (SetupDiGetDeviceRegistryProperty(
                deviceInfoSet, ref devInfoData, property, out _, buffer, requiredSize, out _))
            {
                return Marshal.PtrToStringAuto(buffer);
            }
            return null;
        }
        finally
        {
            // Always free memory allocated with AllocHGlobal.
            Marshal.FreeHGlobal(buffer);
        }
    }

    // Look for VID and PID pieces in a USB device path, for example "vid_046d&pid_c08b".
    private static (string vid, string pid) ParseVidPid(string path)
    {
        // Use placeholders if the path does not contain either ID.
        string vid = "????";
        string pid = "????";

        // Break the path into smaller pieces at '#' and '&' so each ID is easy to find.
        string[] parts = path.Split(['#', '&'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            // Ignore capitalization differences; the ID itself comes after the prefix.
            if (part.StartsWith("vid_", StringComparison.OrdinalIgnoreCase))
                vid = part[4..].ToUpper();
            else if (part.StartsWith("pid_", StringComparison.OrdinalIgnoreCase))
                pid = part[4..].ToUpper();
        }

        // Return both values together as a named tuple.
        return (vid, pid);
    }
}
