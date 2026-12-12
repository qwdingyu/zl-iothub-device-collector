# zl-iothub-device-collector

用 **ZL.IotEngine + ZL.IotDriver 3.1.0** 编写设备采集 C# 程序的可仿写 Skill。覆盖连接初始化、标签地址、批量读取、消息质量与 typed 写值回读；三个示例都包含失败即非零退出的真实断言。

> 本仓库只含方法论、模板和地址资料，不新增产品线。技术内核通过 NuGet 引用，按各自 LICENSE 授权。

## 内容

| 文件 | 作用 |
|------|------|
| `SKILL.md` | 五步工作流与推荐门面用法 |
| `address/` | 17 类协议地址总表；当前 8/17 核心协议详情 + Beckhoff 附加篇。未列协议不得凭总表直接投产 |
| `examples/` | S7、Modbus TCP、三菱 MC 三个断言式示例 |
| `checklist.md` | 编写与验收清单 |
| `RELEASE.md` | 发布检查与版本记录 |

## 快速开始

前置：.NET 8 SDK；仿真器必须常驻，或真实 PLC 可达。以下命令在仓库根目录执行。

```bash
dotnet tool install --tool-path "$HOME/.dotnet/tools" PlcSimulator.Cli --version 2.2.15
"$HOME/.dotnet/tools/plcsim" --headless --stay-alive --auto-start \
  --protocols siemens-s7,modbus-tcp,melsec-mc --ports s7=2002,modbus=31502,melsec-mc=35000
```

另开终端运行示例。

```bash
dotnet run --project examples/CollectorExamples/CollectorExamples.csproj
dotnet run --project examples/ModbusExample/ModbusExample.csproj
dotnet run --project examples/MitsubishiMcExample/MitsubishiMcExample.csproj
```

默认连接 `127.0.0.1` 的 S7 2002、Modbus 31502、MC 35000。Modbus/MC 支持 `--ip`、`--port`；Modbus 还支持 `--station`。

每个示例都会断言：连接成功、点表非空、全部代表点读到预期类型且缓存质量为 Good、至少观察到一次 Good 的 TagValueChange、typed 写成功、独立读回值相等、写后缓存更新。任一项失败都会输出原因并非零退出。

## 推荐入口

```csharp
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

var config = new DeviceConfig();
config.SetParam("Protocol", "siemens-s7");
config.SetParam("DeviceIp", "127.0.0.1");
config.SetParam("Port", 2002);
config.SetParam("TimeoutMs", 5000);
config.SetParam("ReadInterval", 300);
config.RequireTags = true;
config.SetParam("Tags", tags);
using var device = IotDevice.Open(config);
var verified = await device.WriteAndVerifyAsync("COUNT", (short)1234);
```

`DeviceConfig` / `TagItem` 来自 `ZL.IotAbstraction.Tag`；门面来自 `ZL.IotEngine.Orchestration`。驱动由 `ZL.IotDriver` 插件提供，宿主同时引用 Engine 与 Driver。写入点必须显式设置 `AccessMode = AccessMode.ReadWrite`。

## 地址口径

- `address/README.md` 是 **17 类总表**，不是 17 份完整协议手册。
- 当前详情覆盖 8/17：S7、Modbus、MC、Omron FINS、Fatek、Allen-Bradley、Keyence、GE SRTP；另有 Beckhoff ADS 附加篇。
- 未列协议必须先查厂商资料、当前驱动实现并完成边界仿真，不得凭总表直接投产。
- Modbus 3.1.0 已支持 `40001` 一基归一；新代码推荐纯数字零基并显式写 `ModbusAddressing=raw`。`modicon` 为默认值，按五位文档地址解释并归一。详见 `address/modbus.md`。
- S7/MC 示例的 `TimeoutMs` 会透传到驱动。3.1.0 的 `modbus-tcp` 描述符尚未透传该键，因此 Modbus 示例不配置它，也不把它当作已生效的超时。

## 授权

评估/开发/测试按许可执行；生产/商业需授权，以 LICENSE 为准。本仓库不以“免费生产”作为使用承诺。

## 许可

本仓库的方法论、模板、示例和地址资料采用 MIT 许可，商业内核例外见 `LICENSE`。ZL.IotEngine、ZL.IotDriver 及其依赖不因本仓库的 MIT 许可而自动获得授权。
