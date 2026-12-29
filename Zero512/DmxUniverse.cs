// A class that stores the values for one DMX universe.
namespace Zero512;
public class DmxUniverse
{
    // The transmitter reads channel values on another thread, so protect the array
    // while a value is being changed or copied.
    private readonly object _lock = new();

    // Create space for 512 channels.
    // Each byte can hold a value from 0 to 255.
    private readonly byte[] _channels = new byte[512];

    // Set the value of one DMX channel.
    public void SetChannel(int channel, byte value)
    {
        // DMX channels are numbered 1 through 512.
        // Make sure the requested channel is in that range.
        if (channel < 1 || channel > 512)
            throw new ArgumentOutOfRangeException(nameof(channel));

        // C# arrays start at index 0, so channel 1 is stored at index 0.
        lock (_lock)
        {
            _channels[channel - 1] = value;
        }
    }

    public byte GetChannel(int channel)
    {
        if (channel < 1 || channel > 512)
            throw new ArgumentOutOfRangeException(nameof(channel));

        lock (_lock)
        {
            return _channels[channel - 1];
        }
    }

    // Give the transmitter a safe copy of all channel values for one frame.
    public byte[] GetChannelValues()
    {
        lock (_lock)
        {
            return (byte[])_channels.Clone();
        }
    }
}