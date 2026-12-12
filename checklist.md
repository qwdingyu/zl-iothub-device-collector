# 设备采集程序仿写检查清单

> 对照 `SKILL.md` 编写后逐条勾选。不确定就不算通过；地址必须查资料并用读回值验证。

## 0. 写代码前

- [ ] 同时引用 `ZL.IotEngine 3.1.0` 和 `ZL.IotDriver 3.1.0`，无旧包引用；
- [ ] `DeviceConfig` / `TagItem` 来自 `ZL.IotAbstraction.Tag`，门面来自 `ZL.IotEngine.Orchestration`；
- [ ] `Protocol` 使用驱动描述符键，如 `siemens-s7`、`modbus-tcp`、`melsec-mc`；
- [ ] 评估/开发/测试按许可执行，生产/商业需授权，以 LICENSE 为准；
- [ ] 目标 IP / 端口 / 站号 / 机型正确；仿真器使用 `--headless --stay-alive --auto-start`。

## 1. 连接与点表

- [ ] 配置包含 `DeviceId`、`DeviceIp`、`Port`、`Protocol`、`ReadInterval`、`Tags`；
- [ ] `RequireTags=true`，打开后断言点表非空；
- [ ] 写入点显式 `AccessMode=ReadWrite`；
- [ ] `IotDevice.Open(config)` 后断言 `IsConnected`；失败打印 `LastError` 并非零退出。

## 2. 地址

- [ ] 每个地址查过 `address/` 对应详情或厂商资料；未列协议未仅凭总表投产；
- [ ] 核对进制、临界值、位寻址模式、仅字/仅位限制；
- [ ] 边界地址真跑过，读回值正确；
- [ ] `DataTypeCode` 与实际 CLR 类型一致；
- [ ] Modbus 显式选择 `ModbusAddressing=raw`（纯数字零基）或 `modicon`（默认，五位文档地址一基归一）；
- [ ] 已确认 `40001` 在 3.1.0 支持一基归一，不再沿用“未实现”的旧结论；
- [ ] 未把 `HR100` / `COIL1` 当作通用 Modbus 驱动的标准地址；
- [ ] S7/MC 的 `TimeoutMs` 生效；Modbus 3.1.0 未透传该键，不声称已生效。

## 3. 读取与质量

- [ ] 周期采集交给引擎，不手工逐点轮询；
- [ ] 有限等待缓存，断言每个代表点有值、类型正确、`Quality=Good`；
- [ ] 单点诊断读取检查 `DeviceResult<T>.IsSuccess`，失败输出 `Message`；
- [ ] 不把操作结果 `IsSuccess` 当作质量码。

## 4. 事件

- [ ] 使用 `device.Watch` 并释放订阅；
- [ ] 回调检查 `TagValueChange.Quality`，Bad/Uncertain 不直接用于控制；
- [ ] 断言至少观察到一次 Good 的 `TagValueChange`，超时即失败；
- [ ] 回调不执行阻塞 IO。

## 5. 写入与生命周期

- [ ] typed 写值，不传裸字节；
- [ ] `WriteAndVerifyAsync` 的写结果与回读比对均成功；
- [ ] 再用 `ReadAsync<T>` 独立读回并断言值相等；
- [ ] 写后缓存达到目标 Good 值；
- [ ] 所有失败输出原因并返回非零；
- [ ] `using` 释放门面与订阅。

## 6. 最终验收

- [ ] 三个示例 `dotnet build` 均为 0 errors / 0 warnings；
- [ ] 仿真器 smoke 三个示例均退出码 0；
- [ ] 不残留旧包、旧门面、私有路径、内部文档编号或凭据；
- [ ] 授权与 LICENSE 一致。

## 常见症状

| 症状 | 定位 |
|------|------|
| `40001` 读写不是预期寄存器 | 检查 `ModbusAddressing`；`modicon` 归一，`raw` 不归一 |
| `HR100` / `COIL1` 解析失败 | 通用驱动使用纯数字，不要套品牌地址语法 |
| `X010` 与 `X10` 值不同 | MC 的 0 开头按八进制，见 `address/mc.md` |
| `T0.0` 位操作失败 | S7 T/C 仅字访问，见 `address/s7.md` |
| 有值但类型不符 | 核对 `DataTypeCode` 与缓存 CLR 类型 |
| 写入成功但业务无变化 | 检查质量码、标签 Id、写后缓存与变化事件 |
