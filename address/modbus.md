# Modbus 地址速查（3.1.0）

> 适用范围：`Protocol=modbus-tcp` 的通用 `ModbusTcpDriver`。品牌子类的符号地址映射不在本文范围。

## 一、先选地址解释模式

| 配置 | 含义 | 示例 |
|------|------|------|
| `ModbusAddressing=raw`（新代码推荐） | 纯数字就是零基 PDU 地址，不做五位解释或一基归一 | `100` = HR 偏移 100；`0` = HR 偏移 0（默认区 HR） |
| `ModbusAddressing=modicon`（默认） | 按五位文档地址解释区域，并做一基归一 | `40001` = HR 偏移 0；`30001` = IR 偏移 0；`00001` = 线圈偏移 0 |

**3.1.0 已支持 `40001` 一基归一**，读写路径均归一。此前“40001 未实现”的结论已过期。新代码仍推荐纯数字零基，并显式写 `ModbusAddressing=raw`，避免不同厂商文档约定造成歧义。

通用驱动不把 `HR100`、`COIL1`、`4X0010` 当作标准地址语法；这些是其他栈或品牌扩展的写法，不要直接套用。

## 二、示例配置

```csharp
config.SetParam("Protocol", "modbus-tcp");
config.SetParam("Station", 1);
config.SetParam("ModbusAddressing", "raw");
config.SetParam("DefaultArea", "HR"); // raw 下裸数字默认区，仅 HR 或 IR
```

对应点位：

| 用途 | 地址 | 数据类型 | 功能码 |
|------|------|----------|--------|
| 保持寄存器偏移 100 | `100` | short / float / int | FC03 读，FC06/FC16 写 |
| 保持寄存器偏移 102 | `102` | float | FC03 读 |
| 输入寄存器偏移 0 | 在 modicon 模式下用 `30001` | short | FC04 |

线圈/离散输入是独立区域，通过功能码表达，不是普通寄存器地址加 `.bit`。raw 模式下字类型裸数字默认区为 HR/IR；bool 按线圈/离散输入语义解析，具体以点表、数据类型和当前驱动行为为准。

## 三、超时键边界

3.1.0 的 `modbus-tcp` 描述符尚未把 `TimeoutMs` 透传给驱动构造器。因此配置 `TimeoutMs` **不代表 Modbus TCP 已按该值超时**；本仓示例不配置该键。需要严格 I/O 超时的宿主应在引擎支持的 `IoTimeout` 层另行评估，并实测确认。

## 四、验证

- [ ] 明确使用 `raw` 还是 `modicon`，不混用两种约定；
- [ ] `40001` 在 modicon 下读写均命中 HR 偏移 0；
- [ ] 边界地址 0、相邻寄存器、类型宽度均读回正确；
- [ ] 站号正确，写后值相等；
- [ ] 未把品牌符号地址直接用于通用驱动。
