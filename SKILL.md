---
name: zl-iothub-device-collector
description: 用 ZL.IotEngine + ZL.IotDriver 3.1.0 编写设备采集 C# 程序的可仿写方法论。覆盖连接初始化、标签与地址、批量读取、质量与变化事件、typed 写值回读；需要生成或审查 S7、Modbus、三菱 MC 采集程序时使用。
---

# ZL.IotEngine + ZL.IotDriver 设备采集 Skill

本 Skill 教如何用 3.1.0 的推荐门面写对一台 PLC 的采集程序：连接、点表、周期采集、质量码、变化事件和写后验证形成闭环。不新增产品线，也不替代厂商协议手册。

## 何时使用

- 编写“连接一台 PLC 并周期采集标签”的 C# 程序；
- 为新设备配置点表或审查地址；
- 生成或检查 S7、Modbus TCP、三菱 MC 的采集与写入代码。

## 前置

- 同时引用 `ZL.IotEngine 3.1.0` 与 `ZL.IotDriver 3.1.0`；
- `DeviceConfig` / `TagItem` 使用 `ZL.IotAbstraction.Tag`；
- 门面 `IotDevice` 使用 `ZL.IotEngine.Orchestration`；
- .NET 8+；目标 PLC 可达，或 `PlcSimulator.Cli 2.2.15` 以 `--headless --stay-alive --auto-start` 常驻；
- 评估/开发/测试按许可执行，生产/商业需授权，以 LICENSE 为准。

## 第 1 步：连接与初始化

- [ ] 用 `DeviceConfig.SetParam` 设置 `DeviceId`、`DeviceIp`、`Port`、`Protocol`；
- [ ] S7 配置 `Rack` / `Slot`，S7/MC 配置 `TimeoutMs=5000`；Modbus 3.1.0 不透传该键，不配置也不声称生效；
- [ ] 设置 `ReadInterval`、`RequireTags=true` 和内联 `Tags`；
- [ ] 用 `using var device = IotDevice.Open(config)` 打开设备；
- [ ] 断言 `device.IsConnected`；失败时输出 `device.LastError` 并非零退出。

参考 `examples/CollectorExamples/Program.cs`、`examples/ModbusExample/Program.cs`、`examples/MitsubishiMcExample/Program.cs`。批量读取的地址合并由引擎自动规划，不手工逐标签轮询。

## 第 2 步：标签表与地址

- [ ] 地址先查 `address/`，再查厂商资料和当前驱动实现，禁止凭记忆写；
- [ ] 四维核对：进制、临界值、位寻址模式、仅字/仅位限制；
- [ ] `DataTypeCode` 与点表类型一致；
- [ ] 写入点显式设置 `AccessMode = AccessMode.ReadWrite`，其余保持只读；
- [ ] 边界地址通过仿真或真实设备读回验证，值正确才算通过。

`address/` 是 17 类总表，当前只有 8/17 核心协议详情（S7、Modbus、MC、Omron、Fatek、AB、Keyence、GE）及 Beckhoff 附加篇。未列协议不得凭总表直接投产。

## 第 3 步：数据读取与缓存质量

- [ ] 设备打开后由引擎按 `ReadInterval` 自动批量采集；
- [ ] 用 `device.TryGetCached(tagId, out value, out quality, out timestamp)` 检查缓存；
- [ ] 断言点表非空、每个代表点有值、CLR 类型与 `DataTypeCode` 一致、`quality == TagQuality.Good`；
- [ ] 诊断单点时才用 `await device.ReadAsync<T>(tagId)`，并检查 `IsSuccess` / `Message`；
- [ ] 等待必须有有限超时，失败输出缺失点及实际质量/类型。

`DeviceResult<T>` 表示操作成败，不含质量字段；质量来自缓存或变化事件。

## 第 4 步：变化事件与质量

- [ ] 用 `device.Watch(tagIds, handler)` 订阅本设备点位变化，并释放返回的 `IDisposable`；
- [ ] 回调读取 `TagValueChange.Value`、`TagId`、`Quality`；
- [ ] 业务处理前先检查 `Quality == TagQuality.Good`；
- [ ] 示例断言至少观察到一次 Good 变化事件，超时非零退出；
- [ ] 高频场景按宿主需要增加背压，不在回调里做阻塞 IO。

## 第 5 步：typed 写值与完整验收

- [ ] 写值使用具体类型，如 `(short)1234`，不传裸字节；
- [ ] 用 `await device.WriteAndVerifyAsync(tagId, value)` 同时检查 `WriteResult.IsSuccess` 与 `IsSuccess`；
- [ ] 再用 `ReadAsync<T>` 独立读回，断言值相等；
- [ ] 等待写后缓存达到目标 Good 值，并确认变化事件已观察到；
- [ ] 所有失败输出原因并返回非零；
- [ ] 用 `using` 释放门面与订阅，最后通过 `checklist.md`。

## 协议要点

- S7：T/C 仅字访问；V 区隐含 DB1；详见 `address/s7.md`。
- Modbus：3.1.0 支持 `40001` 一基归一。推荐纯数字零基并显式 `ModbusAddressing=raw`；`modicon` 为默认值。通用驱动不把 `HR100` / `COIL1` 当标准输入。`modbus-tcp` 描述符尚未透传 `TimeoutMs`，不要假装该配置已生效。详见 `address/modbus.md`。
- MC：X/Y/DX/DY 以 0 开头按八进制；S/C/T 子类型有白名单；3.1.0 示例采用 D 字区，位区批量读取先做专项验证。详见 `address/mc.md`。
- 其他协议的地址差异见 `address/README.md` 总表；投产前必须补足对应详情与边界验证。

## 验收

- [ ] 三个示例构建均为 0 errors / 0 warnings；
- [ ] 仿真器 smoke 中三个示例全部退出码为 0；
- [ ] 点表、类型、Good 质量、变化事件、typed 写和回读均有断言；
- [ ] 不残留旧包、旧门面或内部资料引用；
- [ ] 授权描述与 LICENSE 一致。
