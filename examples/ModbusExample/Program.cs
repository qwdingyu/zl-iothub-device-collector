// Modbus TCP 采集示例：ZL.IotEngine + ZL.IotDriver 3.1.0。
// 运行：dotnet run --project examples/ModbusExample/ModbusExample.csproj [--ip 127.0.0.1] [--port 31502] [--station 1]
// 本示例显式使用 ModbusAddressing=raw：纯数字就是零基 PDU 地址，默认区 HR。
// TimeoutMs 不在本示例配置：3.1.0 的 modbus-tcp 描述符尚未把该键透传给驱动。

using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Models;
using ZL.IotEngine.Orchestration;

namespace ZL.IotEngine.ModbusExample;

internal static class Program
{
    private const string DeviceId = "MODBUS-DEMO";
    private const string CountTagId = "HR_COUNT";
    private static int _goodChanges;
    private static int _countChanges;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            var ip = GetArg(args, "--ip", "127.0.0.1");
            var port = int.TryParse(GetArg(args, "--port", "31502"), out var p) ? p : 31502;
            var station = byte.TryParse(GetArg(args, "--station", "1"), out var st) ? st : (byte)1;

            var tags = new List<TagItem>
            {
                new() { Id = "COIL_RUN", Address = "0", DataTypeCode = "bool", TagType = "M", AccessMode = AccessMode.ReadOnly },
                new() { Id = "HR_COUNT", Address = "100", DataTypeCode = "short", TagType = "M", AccessMode = AccessMode.ReadWrite },
                new() { Id = "HR_TEMP", Address = "102", DataTypeCode = "float", TagType = "M", AccessMode = AccessMode.ReadOnly }
            };
            var config = new DeviceConfig();
            config.SetParam("DeviceId", DeviceId);
            config.SetParam("DeviceIp", ip);
            config.SetParam("Port", port);
            config.SetParam("Station", station);
            config.SetParam("Protocol", "modbus-tcp");
            config.SetParam("ModbusAddressing", "raw");
            config.SetParam("ReadInterval", 500);
            config.RequireTags = true;
            config.SetParam("Tags", tags);

            Require(tags.Count > 0 && config.GetParam("Tags") is IEnumerable<TagItem> configuredTags
                && configuredTags.Count() == tags.Count, "点表归一化失败：TagItem 数量不一致");
            using var device = IotDevice.Open(config);
            Require(device.IsConnected, $"连接失败：{device.LastError}");

            using var watch = device.Watch(tags.Select(t => t.Id), change =>
            {
                if (change.Quality != TagQuality.Good) return;
                Interlocked.Increment(ref _goodChanges);
                if (change.TagId == CountTagId && change.Value is short current)
                    Interlocked.Increment(ref _countChanges);
                Console.WriteLine($"[变更] {change.TagId}={change.Value} Quality={change.Quality}");
            });

            await WaitForTagsAsync(device, tags);
            var initial = await ReadAsync<short>(device, CountTagId);
            var target = (short)(initial == 1234 ? 1235 : 1234);
            var changesBeforeWrite = Volatile.Read(ref _countChanges);
            var verify = await device.WriteAndVerifyAsync(CountTagId, target);
            Require(verify.WriteResult.IsSuccess,
                $"typed 写失败：{verify.WriteResult.Message} (Kind={verify.WriteResult.Kind})");
            Require(verify.IsSuccess,
                $"写回不一致：写入={verify.Written}，读回={verify.ReadBack}，原因={FailureReason(verify)}");
            var readBack = await ReadAsync<short>(device, CountTagId);
            Require(readBack == target, $"独立读回值不等：期望={target}，实际={readBack}");

            await WaitForCachedValueAsync(device, CountTagId, target);
            await WaitForCountChangeAsync(changesBeforeWrite);
            Require(Volatile.Read(ref _goodChanges) > 0, "未观察到任何 Good 的 TagValueChange");
            Console.WriteLine("[OK] Modbus：连接、点表、类型、质量、事件、typed 写与回读断言全部通过。");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[FAIL] Modbus 示例：{ex.Message}");
            return 1;
        }
    }

    private static async Task WaitForTagsAsync(IotDevice device, IEnumerable<TagItem> tags)
    {
        // 显式映射，避免把 C# 类型别名当作 System 命名空间类型名。
        var expected = tags.ToDictionary(t => t.Id, t => t.DataTypeCode switch
        {
            "bool" => typeof(bool),
            "short" => typeof(short),
            "int" => typeof(int),
            "float" => typeof(float),
            "ushort" => typeof(ushort),
            _ => throw new InvalidOperationException($"示例未登记类型：{t.DataTypeCode}")
        });
        var deadline = DateTime.UtcNow.AddSeconds(15);
        var missing = new List<string>();
        while (DateTime.UtcNow < deadline)
        {
            missing.Clear();
            foreach (var tag in expected)
            {
                if (!device.TryGetCached(tag.Key, out object? value, out var quality, out _))
                    missing.Add($"{tag.Key} 无缓存");
                else if (quality != TagQuality.Good)
                    missing.Add($"{tag.Key} Quality={quality}");
                else if (value is null || value.GetType() != tag.Value)
                    missing.Add($"{tag.Key} 类型={value?.GetType().Name ?? "null"}，期望={tag.Value.Name}");
            }
            if (missing.Count == 0)
            {
                Console.WriteLine("[OK] 点表全部读到，且类型与质量正确。");
                return;
            }
            await Task.Delay(200);
        }
        throw new InvalidOperationException("等待点表超时：" + string.Join("；", missing));
    }

    private static async Task<T> ReadAsync<T>(IotDevice device, string tagId)
    {
        var result = await device.ReadAsync<T>(tagId);
        Require(result.IsSuccess, $"读取 {tagId} 失败：{result.Message}");
        return result.Content;
    }

    // 稳定初值不会触发 TagChanges，因此必须验证写后新值的事件，不能等待首次变化。
    private static async Task WaitForCountChangeAsync(int changesBeforeWrite)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref _countChanges) <= changesBeforeWrite && DateTime.UtcNow < deadline)
            await Task.Delay(100);
        Require(Volatile.Read(ref _countChanges) > changesBeforeWrite,
            "写后未观察到 COUNT 的 Good TagValueChange");
    }

    private static async Task WaitForCachedValueAsync(IotDevice device, string tagId, short expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (device.TryGetCached(tagId, out object? value, out var quality, out _)
                && quality == TagQuality.Good && value is short current && current == expected)
                return;
            await Task.Delay(100);
        }
        throw new InvalidOperationException($"写后缓存未更新为 {expected}");
    }

    private static string FailureReason<T>(WriteVerifyResult<T> result) =>
        result.ReadResult?.IsSuccess == true ? "值不相等" : result.ReadResult?.Message ?? "未知原因";

    private static string GetArg(string[] args, string key, string fallback)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == key) return args[i + 1];
        return fallback;
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
