// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace hMailServer.Web.ActiveSync;

public sealed class FolderState
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public string Parent { get; set; } = "0";
    public int Type { get; set; }
}

/// <summary>What the device has of a folder. The state before is kept in case an answer is lost.</summary>
public sealed class CollectionState
{
    public int Key { get; set; }
    public uint Validity { get; set; }
    public Dictionary<string, string> Items { get; set; } = [];
    public Dictionary<string, string>? PreviousItems { get; set; }

    /// <summary>The identifiers of the items the device added with the last request, so that they are not added twice.</summary>
    public Dictionary<string, string> Added { get; set; } = [];

    /// <summary>What the folder looked like, to discover changes without reading all messages.</summary>
    public string Snapshot { get; set; } = "";

    public int Filter { get; set; }
}

public sealed class DeviceState
{
    public string User { get; set; } = "";
    public string Device { get; set; } = "";
    public string Type { get; set; } = "";
    public int FolderKey { get; set; }
    public Dictionary<string, FolderState> Folders { get; set; } = [];
    public Dictionary<string, CollectionState> Collections { get; set; } = [];
    public int Heartbeat { get; set; }
    public string[] PingFolders { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public SemaphoreSlim Lock { get; } = new(1, 1);
}

/// <summary>
/// Remembers what every device has. If the state is lost, the device is told to begin again, and
/// nothing but time is lost.
/// </summary>
public sealed class DeviceStore(WebOptions options, ILogger<DeviceStore> logger)
{
    private const int MaxDevicesPerUser = 20;

    private readonly ConcurrentDictionary<string, DeviceState> _devices = new();

    private string GetDirectory(string user) => Path.Combine(options.DataDirectory, "Devices", Hash(user.ToLowerInvariant()));

    private string GetFile(string user, string device) => Path.Combine(GetDirectory(user), Hash(device) + ".json");

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 16);

    public DeviceState Get(string user, string device, string type) => _devices.GetOrAdd(GetFile(user, device), file =>
    {
        try
        {
            if (File.Exists(file) && JsonSerializer.Deserialize<DeviceState>(File.ReadAllBytes(file)) is { } state)
                return state;
        }
        catch (Exception error) when (error is JsonException or IOException)
        {
            logger.LogWarning(error, "The state of a device can not be read. The device begins again.");
        }

        return new DeviceState { User = user, Device = device, Type = type };
    });

    /// <summary>Only to be called while the lock of the device is held.</summary>
    public void Save(DeviceState state)
    {
        string directory = GetDirectory(state.User);
        string file = GetFile(state.User, state.Device);
        Directory.CreateDirectory(directory);

        if (!File.Exists(file))
        {
            // Someone with a password could otherwise fill the disk with new devices.
            foreach (FileInfo old in new DirectoryInfo(directory).GetFiles("*.json").OrderByDescending(item => item.LastWriteTimeUtc).Skip(MaxDevicesPerUser - 1))
            {
                _devices.TryRemove(old.FullName, out _);
                old.Delete();
            }
        }

        File.WriteAllBytes(file + ".new", JsonSerializer.SerializeToUtf8Bytes(state));
        File.Move(file + ".new", file, true);
    }
}
