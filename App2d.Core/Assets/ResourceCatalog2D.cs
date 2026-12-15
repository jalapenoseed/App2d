using App2d.Core.IO;
using App2d.Core.Json;
using App2d.Core.Validation;
using System.Text.Json;

namespace App2d.Core.Assets;

/// <summary>
/// Thread-safe typed resource lookup over <see cref="ResourceManager2D"/>, mapping each resource type to a subfolder under
/// <see cref="Root"/>. Definitions may come from C# factories or JSON files; having both for the same key is rejected as a
/// name clash so neither source ever silently shadows the other.
/// </summary>
public sealed class ResourceCatalog2D(string root) : IDisposable
{
    private sealed record Kind(string Folder, bool ReadsJson, Action<object>? Validate, Action<string, string> RegisterDiskFile)
    {
        public Dictionary<string, object> Resolved { get; } = [with(StringComparer.Ordinal)];
    }

    private sealed class Slot(Type type, string source, bool fromFile, Func<object> loader, Action markLoaded)
    {
        public Type Type { get; } = type;
        public string Source { get; } = source;
        public bool FromFile { get; } = fromFile;
        public Func<object> Loader { get; } = loader;
        public Action MarkLoaded { get; } = markLoaded;
        public Lock Gate { get; } = new();
        public object? Value;
        public int LoadingThreadId;
    }

    private readonly ResourceManager2D _resources = new();
    private readonly Dictionary<Type, Kind> _kinds = [];
    private readonly Dictionary<string, Slot> _slots = [with(StringComparer.Ordinal)];
    private readonly Lock _gate = new();
    private bool _disposed;

    public string Root { get; } = Path.GetFullPath(Ensure.RequireNotNullOrWhiteSpace(root));

    public void DefineKind<T>(string folder, bool readsJson = true, Action<T>? validate = null) where T : class
    {
        Ensure.NotNullOrWhiteSpace(folder);
        var trimmed = folder.Trim('/');
        Action<object>? check = validate is null ? null : value => validate((T)value);
        void RegisterDiskFile(string key, string fullPath) => AddJsonSlot<T>(key, fullPath, check);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_kinds.TryAdd(typeof(T), new(trimmed, readsJson, check, RegisterDiskFile)))
                throw new ArgumentException($"Resource kind '{typeof(T).Name}' is already defined.", nameof(T));
        }
    }

    public void Register<T>(string name, Func<T> create, string source) where T : class
    {
        Ensure.NotNull(create);
        Ensure.NotNullOrWhiteSpace(source);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var (key, kind) = KeyFor(typeof(T), name);
            Slot? slot = new Slot(typeof(T), source, false,
                () => Validate(create() ?? throw new InvalidOperationException($"Resource '{key}' loader returned null."), kind.Validate),
                () => _resources.Load<T>(key));
            _resources.Register<T>(key, () => (T)slot!.Value!, source);
            _slots.Add(key, slot);
        }
    }

    /// <summary>Declares a required disk resource and its type, including files in folders shared by several kinds.</summary>
    public void RequireFile<T>(string name) where T : class
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var (key, kind) = KeyFor(typeof(T), name);
            if (!kind.ReadsJson) throw new InvalidOperationException($"Resource kind '{typeof(T).Name}' is C#-only.");
            kind.RegisterDiskFile(key, FilePaths.ResolveUnderRoot(Root, key + ".json"));
        }
    }

    public bool IsRegistered<T>(string name) where T : class
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var (key, _) = KeyFor(typeof(T), name);
            return _slots.TryGetValue(key, out var slot) && slot.Type == typeof(T);
        }
    }

    public T Get<T>(string name) where T : class
    {
        Slot slot;
        string key;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (name is not null && _kinds.TryGetValue(typeof(T), out var fastKind) && fastKind.Resolved.TryGetValue(name, out var fastValue))
            {
                return (T)fastValue;
            }
            (key, var kind) = KeyFor(typeof(T), name!);
            if (_slots.TryGetValue(key, out slot!))
            {
                if (slot.Type != typeof(T))
                    throw new InvalidOperationException($"Resource '{key}' is declared as {slot.Type.Name}, requested as {typeof(T).Name}.");
                EnsureNoFileClash(key, slot);
            }
            else
            {
                if (!kind.ReadsJson)
                    throw new KeyNotFoundException($"Resource '{key}' has no registered C# definition.");
                if (SharesFileFolder(kind))
                    throw new InvalidOperationException($"Resource '{key}' needs an explicit file declaration because several resource types share '{kind.Folder}'.");
                var path = FilePaths.ResolveUnderRoot(Root, key + ".json");
                if (!File.Exists(path)) throw new FileNotFoundException($"Resource '{key}' was not found at '{path}'.", path);
                slot = AddJsonSlot<T>(key, path, kind.Validate);
            }
        }

        var resolved = RequireType<T>(key, ResolveSlot(key, slot));
        lock (_gate)
        {
            if (!_disposed && _kinds.TryGetValue(typeof(T), out var cacheKind))
            {
                cacheKind.Resolved[name!] = resolved;
            }
        }
        return resolved;
    }

    private bool SharesFileFolder(Kind kind)
    {
        foreach (var other in _kinds.Values)
        {
            if (!ReferenceEquals(kind, other) && other.ReadsJson && other.Folder == kind.Folder) return true;
        }
        return false;
    }

    /// <summary>Loads or returns a registered resource by its full catalog key (such as <c>materials/render/armor/steel</c>).</summary>
    public object Load(string key) => Load(key, verifyDisk: false);

    private object Load(string key, bool verifyDisk)
    {
        Ensure.NotNullOrWhiteSpace(key);
        Slot slot;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_slots.TryGetValue(key, out slot!))
                throw new KeyNotFoundException($"Resource '{key}' is not registered.");
            EnsureNoFileClash(key, slot);
        }

        // An explicit preflight checks today's file even if a caller already holds yesterday's cached instance.
        if (verifyDisk && slot.FromFile && Volatile.Read(ref slot.Value) is not null) return slot.Loader();
        return ResolveSlot(key, slot);
    }

    private void EnsureNoFileClash(string key, Slot slot)
    {
        if (slot.FromFile) return;
        var path = FilePaths.ResolveUnderRoot(Root, key + ".json");
        if (File.Exists(path)) throw FileClash(key, slot.Source, path);
    }

    private static InvalidOperationException FileClash(string key, string source, string path) =>
        new($"Resource '{key}' is defined in both C# ({source}) and '{path}'. Rename or remove one definition.");

    /// <summary>Discovers JSON files, rejecting conflicting definitions and files whose type cannot be determined.</summary>
    public void DiscoverFiles()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var discovered = new List<(Kind Kind, string Key, string File)>();
            foreach (var group in _kinds.Values.GroupBy(k => k.Folder, StringComparer.Ordinal))
            {
                var fileKinds = group.Where(k => k.ReadsJson).ToArray();
                var directory = FilePaths.ResolveUnderRoot(Root, group.Key);
                if (!Directory.Exists(directory)) continue;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var file in Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
                    if (!relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    var name = relative[..^".json".Length].ToLowerInvariant();
                    ValidateName(name);
                    var key = $"{group.Key}/{name}";
                    if (!seen.Add(key)) throw new InvalidDataException($"More than one JSON file defines resource '{key}' under '{directory}'.");
                    if (_slots.TryGetValue(key, out var declared))
                    {
                        if (!declared.FromFile) throw FileClash(key, declared.Source, file);
                        continue;
                    }
                    if (fileKinds.Length == 0)
                        throw new InvalidDataException($"Resource '{key}' at '{file}' is in a C#-only folder.");
                    if (fileKinds.Length > 1)
                        throw new InvalidDataException($"Resource '{key}' at '{file}' must declare its type because several kinds share '{group.Key}'.");
                    discovered.Add((fileKinds[0], key, file));
                }
            }
            foreach (var entry in discovered) entry.Kind.RegisterDiskFile(entry.Key, entry.File);
        }
    }

    /// <summary>Checks the catalog before play, including every declared file, factory, and dependency it loads.</summary>
    public void ValidateAll(Action<object>? validateDependencies = null)
    {
        DiscoverFiles();
        foreach (var info in Snapshot())
        {
            try
            {
                var value = Load(info.Key, verifyDisk: true);
                validateDependencies?.Invoke(value);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException or NotSupportedException or FormatException)
            {
                throw new InvalidDataException($"Invalid resource '{info.Key}' ({info.Source}): {error.Message}", error);
            }
        }
    }

    public IReadOnlyList<ResourceInfo2D> Snapshot()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _resources.Snapshot();
        }
    }

    private Slot AddJsonSlot<T>(string key, string jsonPath, Action<object>? validate) where T : class
    {
        Slot? slot = null;
        slot = new Slot(typeof(T), jsonPath, true, () => ReadJson<T>(key, jsonPath, validate), () => _resources.Load<T>(key));
        _resources.Register<T>(key, () => (T)slot!.Value!, source: jsonPath);
        _slots.Add(key, slot);
        return slot;
    }

    private object ResolveSlot(string key, Slot slot)
    {
        if (Volatile.Read(ref slot.Value) is { } ready)
        {
            return ready;
        }

        lock (slot.Gate)
        {
            if (slot.Value is { } loaded)
            {
                return loaded;
            }

            var threadId = Environment.CurrentManagedThreadId;
            if (slot.LoadingThreadId == threadId)
            {
                throw new InvalidOperationException($"Resource '{key}' is already loading.");
            }

            slot.LoadingThreadId = threadId;
            try
            {
                var created = slot.Loader();
                lock (_gate)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    Volatile.Write(ref slot.Value, created);
                    slot.MarkLoaded();
                }
                return created;
            }
            finally
            {
                slot.LoadingThreadId = 0;
            }
        }
    }

    private static T RequireType<T>(string key, object value) where T : class =>
        value as T ?? throw new InvalidOperationException($"Resource '{key}' is {value.GetType().Name}, not {typeof(T).Name}.");

    private (string Key, Kind Kind) KeyFor(Type type, string name)
    {
        ValidateName(name);
        if (!_kinds.TryGetValue(type, out var kind))
            throw new NotSupportedException($"Unknown resource type '{type.Name}'.");
        return ($"{kind.Folder}/{name.ToLowerInvariant()}", kind);
    }

    private static void ValidateName(string name)
    {
        Ensure.NotNullOrWhiteSpace(name);
        foreach (var segment in name.Split('/'))
        {
            if (segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' ') ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || segment.Contains('\\'))
            {
                throw new ArgumentException($"Invalid resource name '{name}'.", nameof(name));
            }
        }
    }

    private static T ReadJson<T>(string key, string path, Action<object>? validate) where T : class
    {
        try
        {
            using var file = File.OpenRead(path);
            var asset = JsonSerializer.Deserialize<T>(file, JsonProfiles.Objects) ?? throw new JsonException("Empty definition.");
            try
            {
                return Validate(asset, validate);
            }
            catch (Exception error) when (error is FileNotFoundException or KeyNotFoundException)
            {
                throw new InvalidDataException($"Invalid reference: {error.Message}", error);
            }
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new FileNotFoundException($"Resource '{key}' was not found at '{path}'.", path, error);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException or FormatException or NotSupportedException)
        {
            throw new InvalidDataException($"Invalid resource '{key}' at '{path}': {error.Message}", error);
        }
    }

    private static T Validate<T>(T asset, Action<object>? validate) where T : class
    {
        if (asset is IValidatable validatable) validatable.Validate();
        validate?.Invoke(asset);
        return asset;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var kind in _kinds.Values) kind.Resolved.Clear();
            _slots.Clear();
            _resources.Dispose();
        }
    }
}
