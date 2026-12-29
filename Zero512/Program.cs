using Zero512;

List<UsbInterfaceInfo> devices = UsbEnumerator.GetUsbInterfaces();

Console.WriteLine($"Found {devices.Count} USB interfaces");
UsbEnumerator.ListUsbInterfaces();

Console.WriteLine("Please select the interface for DMX output, using the device numbers.");
if (int.TryParse(Console.ReadLine(), out int choice) && choice >= 0 && choice <= devices.Count)
{
    UsbInterfaceInfo selected = devices[choice];
    
    Console.WriteLine($"\nName: {selected.Name}");
    Console.WriteLine($"Manufacturer: {selected.Manufacturer}");
}
else
{
    Console.WriteLine("Invalid selection.");
}