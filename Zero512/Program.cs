using Zero512;

// Program contains the methods that run the command-line application.
internal class Program
{
    // Main is the first method C# runs when the application starts.
    private static void Main()
    {
        // Main must be static, so create a Program object to use its instance methods.
        var program = new Program();
        program.Run();
    }

    // Run the app's steps using regular (non-static) methods.
    private void Run()
    {
        // Ask UsbEnumerator to find connected USB interfaces and return them as a list.
        List<UsbInterfaceInfo> devices = UsbEnumerator.GetUsbInterfaces();

        // Create the in-memory DMX universe. Its channels start at 0.
        DmxUniverse universe = new DmxUniverse();

        Console.WriteLine($"Found {devices.Count} USB interfaces");
        ShowDevices(devices);

        // Ask the user to choose one of the devices shown above.
        UsbInterfaceInfo? selectedDevice = AskUserToSelectDevice(devices);
        if (selectedDevice == null)
        {
            Console.WriteLine("Invalid selection.");
            return;
        }

        ShowSelectedDevice(selectedDevice);

        // Open the FTDI device directly and continuously transmit DMX frames.
        using var dmxOutput = new OpenDmxFtdiOutput("BG031OTN", universe);
        Console.WriteLine("Open TX output is running at 30 frames per second.");
        AskForChannelValues(universe);
    }

    // Print the available devices with the number the user can enter to select one.
    private void ShowDevices(List<UsbInterfaceInfo> devices)
    {
        for (int index = 0; index < devices.Count; index++)
        {
            UsbInterfaceInfo device = devices[index];
            Console.WriteLine($"[{index}] {device.Name}");
            Console.WriteLine($"    Manufacturer: {device.Manufacturer}");
            Console.WriteLine($"    VID / PID: {device.Vid} / {device.Pid}");
        }
    }

    // Read the user's choice and return that device, or null if the input is not valid.
    private UsbInterfaceInfo? AskUserToSelectDevice(List<UsbInterfaceInfo> devices)
    {
        Console.WriteLine("Please select the interface for DMX output, using the device numbers.");

        // TryParse safely converts the text to a number; it returns false if it isn't a number.
        if (!int.TryParse(Console.ReadLine(), out int choice))
            return null;

        // Check the number is a valid position in the devices list.
        if (choice < 0 || choice >= devices.Count)
            return null;

        return devices[choice];
    }

    // Print a few details about the device the user selected.
    private void ShowSelectedDevice(UsbInterfaceInfo device)
    {
        Console.WriteLine($"\nName: {device.Name}");
        Console.WriteLine($"Manufacturer: {device.Manufacturer}");
    }

    // Let the user change multiple channels without resetting the other channel values.
    private void AskForChannelValues(DmxUniverse universe)
    {
        while (true)
        {
            Console.Write("Enter a DMX channel number (1-512), or 0 to quit: ");

            // ReadLine gives us text, so first check that the user entered a number.
            if (!int.TryParse(Console.ReadLine(), out int channel))
            {
                Console.WriteLine("Please enter a whole number.");
                continue;
            }

            // Entering 0 ends input but leaves the last DMX values being output.
            if (channel == 0)
                return;

            // DMX channels are numbered from 1 to 512.
            if (channel < 1 || channel > 512)
            {
                Console.WriteLine("Channel must be between 1 and 512.");
                continue;
            }

            // Show the current value before asking for a replacement.
            Console.WriteLine($"Channel {channel} currently has value {universe.GetChannel(channel)}.");
            Console.Write($"Enter a new value for channel {channel} (0-255): ");
            if (!byte.TryParse(Console.ReadLine(), out byte newValue))
            {
                Console.WriteLine("Please enter a whole number between 0 and 255.");
                continue;
            }

            // Save the value. The output loop will include it in the next DMX frame.
            universe.SetChannel(channel, newValue);
            Console.WriteLine($"Channel {channel} is now set to {newValue}.");
            Console.WriteLine("The new value will be sent in the next DMX frame.");
        }
    }
}
