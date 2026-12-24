# 架构：翻译时的断网等待

用途：翻译遇到断网或“只在 Wi-Fi 下翻译”时怎么暂停和恢复（TRN-25），两端共用；翻译流程、失败分类和队列见 [architecture-translation.md](architecture-translation.md)，安卓的后台运行见 [architecture-android-translation.md](architecture-android-translation.md)，界面见 [product-design-player-translation.md](../product-design/product-design-player-translation.md) 的 UX-TRN-21。
更新：2026-12-24，v1.1（A3a 已实现 Core 断网等待与两端网络状态来源；补充虚拟网卡、VPN 与剧集背景 2 秒复查细化规则）。

## 1. 分工

- 暂停、恢复和计次规则写在 Core 的翻译队列里，两端相同。
- 宿主只实现一个与平台无关的网络状态接口，报告三种情况之一：没有网络、用移动数据、其他网络（Wi-Fi、有线）；状态变化时发事件。每次变化递增一个序号。
- “没有网络”指系统没有任何可用连接。连着局域网但上不了互联网时算有网络，因为用户可能用局域网里的 AI 服务。
- 接口地址是本机（`localhost`、`127.0.0.1`、`[::1]`）时不看网络状态，始终可以发请求。

| 宿主 | 来源 |
| --- | --- |
| Windows | `NetworkInformation.GetInternetConnectionProfile` 和 `NetworkStatusChanged`，同时过滤 IANA 类型 53 等虚拟网卡（避免 sing-box 等代理虚拟网卡在拔掉网线后仍报告 `InternetAccess`）。不用 `NetworkInterface.GetIsNetworkAvailable`。Windows 始终不报告“用移动数据”，也没有“只在 Wi-Fi 下翻译”设置 |
| 安卓 | `ConnectivityManager` 的默认网络回调（`OnAvailable`、`OnCapabilitiesChanged`、`OnLost`、`OnBlockedStatusChanged`）。同时识别底层网络与 VPN 传输，避免开启 VPN 时误判网络类型；系统临时不让应用联网（`onBlockedStatusChanged`）也按没有网络处理 |

## 2. 暂停

下面任一条件成立时，当前任务进入等待：

- 没有网络：等待原因是“网络”。
- “只在 Wi-Fi 下翻译”打开，并且正在用移动数据：等待原因是“Wi-Fi”。

进入等待时：

1. 不再发出新批次，也不开始准备剧集背景。
2. 主动取消在途请求，不等 90 秒超时。这些批次退回“等待”，不计入重试次数。没收完的回复作废，已经写进 `cue_result` 的条目保留。
3. 正在准备剧集背景时取消这次准备，恢复后重新开始，60 秒时限重新计算。否则断网会让整个修订锁定为“无对照表”。如果背景请求先报 `Network` 错误，会先等 2 秒再复查网络状态；若期间断网则按等待处理并在恢复后重做。

等待中的任务仍是活动任务：`JobState` 不变，快照加一个等待原因字段。它继续占着队首，后面的任务照常排队。“用时”不含等待的时间。

在没有网络时点“开始翻译”，任务照常建立并直接进入等待。

## 3. 恢复

条件不再成立时立即恢复，不需要用户操作；关掉“只在 Wi-Fi 下翻译”也算。恢复后未发出的批次按当时的播放位置重新排序。

## 4. 哪些失败不计次数

系统报告断网常常比请求出错晚，所以不能只看出错那一刻的状态：

- 请求因网络错误或超时失败时，如果网络状态序号在请求发出后变过，这次失败不计次数。
- 序号没变时按原规则计次并退避。退避期间网络断开的，这次失败改为不计次数，任务进入等待。
- 设备有网络而服务连不上，序号不会变，所以仍按 [architecture-translation.md](architecture-translation.md) 第 7.1 节重试 3 次后标为失败，不会一直等下去。

被取消的尝试照常写请求记录，结果记为“已取消”。

## 5. 测试

用假网络状态、假传输层和假延时测 Core 的规则：发请求前断网、接收中断网、退避期间断网、准备剧集背景时断网、等待中点“停止翻译”、只差 Wi-Fi、有网络但服务连不上、本机地址不等待。两端的状态来源在真机上各断网一次验证。
