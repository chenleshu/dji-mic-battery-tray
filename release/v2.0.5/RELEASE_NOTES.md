## 大疆麦克风电量 v2.0.5

v2.0.5 新增 Windows 版 Chatterfly 原生直连启停与首代 DJI Mic Mini 蓝牙直连连接键支持，同时完整保留原有 USB `MI_00` WinUSB 连接键拦截、Typeless `右 Alt` 映射及识别完成后自动回车功能。

### Chatterfly 直连启停（零改键、零冲突）

- 新增 `ChatterflyVoiceBridge` 与托盘预设 **`Chatterfly 语音输入（直连启停）`**（配置值 `keys=chatterfly`）。
- 解决 Windows 版 Chatterfly 底层过滤软件注入键盘快捷键（`LLKHF_INJECTED`），以及默认 `左 Ctrl + 左 Win` 与微信输入法热键冲突的问题。
- 每次短按大疆连接键时读取 `VoiceBarWnd` 状态，通过 Chatterfly 本地 IPC 窗口 `__chatterfly_VoiceInputMessageIpcWnd__` 直接发送启动/停止语音输入指令：按一次开始说话，再按一次停止并落字；无需修改 Chatterfly 快捷键设置，不发送自动回车。
- 托盘菜单可随时一键切回 `右 Alt` 继续使用 Typeless 及“识别完成后自动回车（右 Alt）”。

### 首代蓝牙直连连接键与鼠标侧键支持

- 新增 `DjiBluetoothButtonSource`：首代 DJI Mic Mini 蓝牙直连 Windows 时，通过实时 SDP 查询并连接蓝牙 SPP（服务 `1101`），跳过音频负载、对 22 字节状态帧做 CRC 校验并对 500 毫秒内重复脉冲去重，无需安装 WinUSB。
- 与原有 USB 接收器 `MI_00` WinUSB 中断读取并行工作；插拔或断线自动重连。
- `DjiButtonRemapper` 与自定义录键窗口新增鼠标中键及侧键 1/2（`VK_MBUTTON`、`VK_XBUTTON1`、`VK_XBUTTON2`）的 `INPUT_MOUSE` 注入与录制支持。

### 验证结果与边界

- 自动化模型与协议测试扩展至 **196 项断言全部通过**（`.\tests\model.test.ps1`）。
- 当前 Windows 11 实机验证通过：
  - 首代 DJI Mic Mini 蓝牙 SPP（`1101`）与 USB 接收器 `MI_00` WinUSB 双通路实体按键触发均正常；
  - 大疆实体键一按启动 Chatterfly（弹出 `VoiceBarWnd` 并独占打开 DJI 麦克风，不触发内置麦与微信输入法）、再按停止并完成转写落字；
  - 切回 `右 Alt` 预设后 Typeless 听写回归正常。
- 本版本未改动 WinUSB 驱动范围：`MI_01` USB Audio 保持不变，`MI_00` 用于 USB 连接键源头拦截，`MI_06` 用于 USB 电量读取；首代蓝牙直连模式无需 WinUSB。

### 下载文件

- `DJI-Mic-Battery-Tray-v2.0.5.exe`（独立可执行文件，双击即用）
- `DJI-Mic-Battery-Tray-v2.0.5.zip`（EXE、安装/卸载脚本与说明文档；不内置 Zadig）
- `DJI-Mic-Battery-Tray-v2.0.5-source.zip`（完整源码归档）
- `SHA256SUMS.txt`（以上三个资产的 SHA-256 校验和）

请使用同一 Release 中的 `SHA256SUMS.txt` 核对三个下载资产，不要使用旧版本的哈希值。
