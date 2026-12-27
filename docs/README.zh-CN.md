<div align="center">

# Ringo Dead Cells Multiplayer

**给《死亡细胞》加上最多四人的联机：一起闯关，一起打 Boss，一起进门。**

从零编写的开源联机 Mod，基于 [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core)。

[English](../README.md) · **简体中文** · [繁體中文](README.zh-TW.md) · [日本語](README.ja.md) · [Русский](README.ru.md) · [Español](README.es.md)

[![Release](https://img.shields.io/github/v/release/Ringophilia/Ringo-DeadCell-MP?include_prereleases&label=release)](https://github.com/Ringophilia/Ringo-DeadCell-MP/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](../LICENSE)
![Game](https://img.shields.io/badge/Dead%20Cells-v35-c0392b)
![Players](https://img.shields.io/badge/players-2--4-27ae60)
![Status](https://img.shields.io/badge/status-early%20preview-orange)

[功能](#功能) · [安装](#安装) · [怎么玩](#怎么玩) · [联机规则](#联机规则) · [项目状态](#项目状态) · [工作原理](#工作原理) · [从源码构建](#从源码构建) · [常见问题](TROUBLESHOOTING.zh-CN.md)

</div>

> [!WARNING]
> **早期预览版。** 自动化测试在一台电脑上运行最多四个游戏实例。**两台设备、两个真实 Steam 账号之间的联机，以及真人完整通关仍待验证。** 开始前请备份存档，详见[项目状态](#项目状态)。

> [!IMPORTANT]
> **队友请使用同一份安装包。** 当前源码版本为 0.5.0，更新了过门通信协议，旧版 0.4.0 房间会被过滤。体验当前源码可以[在本地打包](#从源码构建)，再把同一份 ZIP 交给队友。

## 功能

| | |
|---|---|
| 🎮 **同一个世界** | 每位玩家在同一局里各控制一个角色，怪物、死亡、掉落都保持同步 |
| 🏠 **房间大厅** | 主菜单选“多人游戏”进入大厅，查看好友和公开房间，新建、加入或管理房间 |
| 👑 **房主管理** | 查看成员、邀请好友、移出玩家、锁定房间、切换公开或好友可见 |
| 🚪 **进门集合** | 顶部显示集合人数，等待时可以取消，全员确认同一个出口后一起出发 |
| 🛟 **倒地救援** | 血量耗尽先倒地，其他队友 30 秒内可以救起；等待期间镜头跟着一位队友 |
| 🏷️ **看得见彼此** | 头顶显示队友名称，站在一起时合并为一行编号。你也解锁了对应服装时，队友会穿上自己的服装。 |
| ⚖️ **按人数平衡** | 每多一位玩家怪物血量就再提高一档，中途有人加入或离开时当前关也会生效；地面装备共享，卷轴、细胞和金币各拿各的 |
| 📈 **进度保护** | 按所有玩家中最低的进度生成关卡；不改写存档里已有的解锁，局内新解锁照常保存 |
| 🗓️ **每日挑战和 Boss Rush** | 房主在大厅开始每日挑战，或在游戏里从 Boss Rush 的门进入，所有人都会一起跟上；一起玩的这一局不会把分数提交到排行榜 |
| 🔌 **随时加入与重连** | 主机可以先玩，朋友中途加入；断线自动重连，崩溃后回到原关并恢复装备；房主离开时，由另一位玩家接管房间 |
| 🌐 **13 种语言** | 大厅和所有提示跟随游戏语言 |

## 安装

**每位玩家都需要：**

1. 正版《死亡细胞》PC 版（Steam），已在 v35 上测试。
2. 安装 [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core)（已在 35.14.2 上测试）。
3. 从 [Releases](https://github.com/Ringophilia/Ringo-DeadCell-MP/releases) 下载同一版本的 `RingoMP-v*.zip`，也可以使用本地打包的文件。
4. 把解压出的 `RingoMP` 文件夹放进游戏目录下的 `coremod\mods\`：

```text
Dead Cells\
└─ coremod\
   └─ mods\
      └─ RingoMP\
         ├─ RingoMP.dll
         ├─ modinfo.json
         └─ LICENSE
```

5. 备份存档：`Steam\userdata\<你的ID>\588650\remote`。
6. 运行 `coremod\core\host\startup\DeadCellsModding.exe` 启动游戏。

> [!TIP]
> 想让朋友**在游戏没打开时**也能直接接受邀请，请在 Steam 的游戏属性里把启动选项设为下面这行（路径换成你自己的）。这项还没有实测：
>
> ```text
> "D:\你的路径\Dead Cells\coremod\core\host\startup\DeadCellsModding.exe" %command%
> ```

遇到问题？请看[常见问题](TROUBLESHOOTING.zh-CN.md)。

## 怎么玩

1. 在主菜单或暂停菜单中打开 **多人游戏**。大厅沿用游戏的鼠标、键盘和手柄操作，选择 **联机指南** 可以随时查看规则。
2. **当房主** 时，选择 **创建房间**，再选择 **邀请好友**。默认仅好友可见。进入 **管理房间** 可以改变可见范围、锁定或解锁房间，也能按名单编号移出玩家。
3. **加入队友** 时，选择可加入的房间。房间较多时选择 **浏览房间** 翻页，也可以 **只看好友房间**。好友房间排在前面，列表每 10 秒自动刷新，已满和锁定的房间不能选择。
4. **开始游戏** 由房主决定。房主可以先开局，队友中途加入。如果已有队友在房间里，请等待进度同步。可以继续已有存档、开新局或开始每日挑战。新开一局可能替换现有进度，需要再次确认。Boss Rush 从游戏内的门进入。

右侧名单标明房主、自己和空位。能直接通信的玩家旁会显示实测往返延迟，单位为毫秒。队员只与房主直接通信。**返回** 会保留联机状态，想断开时请选 **退出房间** 并确认。此时改选 **单人游戏** 也会先询问是否退出联机。取消后会回到原来的选项。

## 联机规则

**过关**

- 按门后进入等待，再按一次或走开 3 格就取消，误按没有代价。
- 画面顶部会显示已集合人数，倒地的玩家算作已到。房主收到本轮所有队员对同一扇门的确认后，全队才会一起出发。
- 掉落、隐藏通道这类不走门的路线，一个人走后其他人会自动跟上。
- 进出子房间（挑战房、银行等）的门也一样：大家一起进去，一起出来。

**死亡**

- 倒地后，画面上方会显示 30 秒倒计时，镜头跟随一位还站着的队友。队友靠近并按住交互键 1.5 秒可以救起你，恢复一半血量。松手或换目标会重置救援进度条。
- 出现救援提示时，交互键会优先救人，避免同时拾取或回收脚下装备。救援完成后，先松键再操作。
- 30 秒内没救起，下一关自动复活。
- 只有所有人都倒下，这一局才结束。

**资源**

| 资源 | 规则 |
|---|---|
| 卷轴、细胞、金币 | 每人一份，各拿各的 |
| 地面的武器、技能、护符 | 全队共享。换下的装备保留原等级和词缀，两件同名装备落在同一格时仍能分开拾取。 |
| 开局军械库 | 各选各的 |
| 怪物掉落 | 每人一份 |

**怪物强度**（起始值，会根据实测调整）：第一位之后每多一位玩家，血量就再加同样一档，伤害不变。

| 类型 | 2 人 | 3 人 | 4 人 |
|---|---|---|---|
| 普通怪 | ×1.5 | ×2.0 | ×2.5 |
| 精英 | ×1.7 | ×2.4 | ×3.1 |
| Boss | ×1.8 | ×2.6 | ×3.4 |

**进度**

- 一局按所有玩家中最低的进度来：取解锁的交集和最少的 Boss 细胞，这样每边才能生成相同的关卡。
- 这只影响读取，不改写存档里已有的解锁；局内新解锁的内容走游戏原本的保存流程，存进各自的存档。

## 项目状态

**已通过自动化测试**（本机同时开 2 到 4 个游戏，部分带 5% 丢包和 80ms 延迟）

- [x] 角色、怪物、动画、受击同步
- [x] 双角色走入桥上竞技场，主角无法被攻击后 Boss 转向队友（单实例测试）
- [x] 进门集合、取消、不同门分流、连续过关
- [x] 倒地、救援、超时复活、全灭后开新局
- [x] 两把同名武器落在同一格、词缀保留、重复同步不会多出装备
- [x] 按最低进度生成相同关卡（在一份存档上模拟）
- [x] 断线重连、对方离开后继续单人
- [x] 中途加入、崩溃后回来并恢复装备和附加词条
- [x] 两人一起进出子房间，双方保持同步
- [x] 三人和四人：互相都能看到，所有人走同一扇门，有人中途离开
- [x] 每日挑战使用相同种子，随后跟随房主进入 Boss Rush 和训练场
- [x] 三个本机实例中由脚本指定新房主，保留关卡、难度并继续过门
- [x] 真实 Steam 好友房间的创建、锁定、关闭后立即重建
- [x] 标题和暂停菜单里的大厅、模拟指针事件、操作确认及长列表翻页
- [x] 13 种语言的菜单文字都能用游戏字体显示

**尚未验证**

- [ ] 两个真实 Steam 账号之间的 P2P 连接和邀请
- [ ] 真人完整打通一局
- [ ] 用真实鼠标和手柄操作大厅
- [ ] 银行和所有类型的子房间（目前用第一关的子房间测试）
- [ ] 联机时写入并读回真实存档
- [ ] Giant、Queen、Dooku、Collector 的正常入场战斗
- [ ] 房主崩溃后回到房间、在继续的存档里当关汇合（已实现，尚未测试）
- [ ] 队友服装的实际显示
- [ ] 从门进入训练模式、每日挑战分数不提交到排行榜（已实现，尚未测试）
- [ ] 不同账号之间由 Steam 自动选出新房主并完成交接

**已知限制**

- 最多 4 人。
- 不支持自定义模式。

欢迎提 [Issue](https://github.com/Ringophilia/Ringo-DeadCell-MP/issues)，请附上 `coremod\logs` 里最新的日志。

## 工作原理

《死亡细胞》全局有约 15600 处不带种子的随机调用，关卡生成还依赖存档内容，所以不能用帧同步。这个 Mod 的做法是**主机拥有世界，每位玩家拥有自己的角色**：

```mermaid
flowchart LR
    subgraph Host["主机"]
        HW["世界：怪物 AI、生命、死亡"]
        HH["自己的角色"]
        HR["每个客户端一个 RemoteHero<br/>重放它的输入"]
    end
    subgraph Client["客户端"]
        CW["木偶怪物：只显示"]
        CH["自己的角色"]
        CR["每位其他玩家一个 RemoteHero<br/>显示他们的角色"]
    end
    HW -- "怪物状态 15Hz、动画、死亡、命中" --> CW
    HH -- "输入和状态 30Hz" --> CR
    CH -- "输入和状态 30Hz" --> HR
```

- **相同的关卡：** 每边都用同一个种子生成，并用怪物和物品算出的签名确认一致。
- **第二个角色：** `RemoteHero` 继承游戏自己的 `Beheaded`，用虚拟手柄驱动，所以武器和技能都走原版逻辑。
- **怪物的目标：** 怪物代码在约 500 处读取 `game.hero`，`HeroFocus` 在怪物运行时把它临时换成最近的玩家。
- **中途加入：** 关卡内容和走过的路线有关，所以新玩家会按主机的路线逐关走到当前关，再补上已死的怪和被动过的物品。继续存档时路线直接从存档读取，房主当前关少掉的怪物和物品也会在朋友这边同样移除。
- **更多玩家：** 每个人只连主机，主机把每位玩家关于自己角色的消息转给其他人。
- **网络：** 使用 Steam 的 `ISteamNetworkingSockets`，P2P 失败时走 Steam 中继；房间就是 Steam 大厅。

| 路径 | 内容 |
|---|---|
| [`mod/RingoMP`](../mod/RingoMP) | Mod 本体：角色、大厅、主菜单、翻译 |
| [`mod/RingoMP/Net`](../mod/RingoMP/Net) | 网络层：同步、集合、救援、物品、进度、传输 |
| [`mod/RingoMP/Dev`](../mod/RingoMP/Dev) | 自动化测试场景 |
| [`tools`](../tools) | 测试脚本和字节码分析工具 |
| [`crates`](../crates) | 早期的 Rust 加载器原型，当前版本不使用 |

## 从源码构建

需要 Windows、[.NET SDK 10](https://dotnet.microsoft.com/download)，以及已安装的 DCCM。

```powershell
$env:DCCM_MDK_ROOT = "D:\你的路径\Dead Cells\coremod\core\mdk"
dotnet build mod\RingoMP\RingoMP.csproj --source "$env:DCCM_MDK_ROOT\packages"
```

默认构建会把 Mod 自动装进 `coremod\mods`。打开 [RingoMP.slnx](../RingoMP.slnx) 可同时查看模组和离线测试项目。只想检查或打包时，可以用以下命令，游戏安装目录会保持原样。离线检查只需要 .NET 10，打包还需要 MDK。检测到 Python 和游戏资源时，脚本会一并检查字体。

```powershell
dotnet build RingoMP.slnx -c Release -p:AutoInstallMod=false --source "$env:DCCM_MDK_ROOT\packages"
dotnet run --project tests\RingoMP.Checks -c Release
tools\package.ps1                    # 输出 build\RingoMP-v0.5.0.zip
```

游戏内测试需要先安装 Mod 并启动 Steam。脚本会在隐藏的 Windows 桌面运行 1 至 4 个静音游戏实例。测试中禁用了游戏进度写入，游戏仍可能创建正常的每日备份。检查失败、提前退出或超时都会让脚本报错。

```powershell
$env:DEADCELLS_DIR = "D:\你的路径\Dead Cells"
tools\net.ps1 240 gather   # 进门集合与连续过关
tools\net.ps1 240 team     # 倒地、救援、共享物品
tools\net.ps1 240 link     # 重连、队友离开后恢复控制
tools\net.ps1 240 rooms    # 一起进出子房间
tools\net.ps1 240 progress # 同一份存档模拟不同解锁进度
tools\net.ps1 240 modes    # 每日挑战、Boss Rush 和训练场
tools\net.ps1 240 handoff  # 三个游戏实例模拟更换房主
tools\bosses.ps1 -Levels Bridge -Subject retarget   # 检查 Boss 切换攻击目标
tools\crowd.ps1 4          # 四人：一起到场、同一扇门、有人离开
tools\join.ps1             # 中途加入与崩溃回归
tools\lobby.ps1            # 仅好友房间和本地模拟列表，截图放在 build 目录
tools\pause.ps1            # 从暂停菜单进入大厅再返回
python -I tools\fontcheck.py "$env:DEADCELLS_DIR\res.pak" mod\RingoMP\Translations.cs
```

测试丢包和延迟时，可在运行脚本前设置 `RINGO_LOSS`（丢包百分比）和 `RINGO_LAG`（单向发送延迟，单位为毫秒）。默认大厅测试不会发送邀请。只有显式使用 `tools\lobby.ps1 -PublicListing` 才会为公开列表测试创建真实的公开 Steam 房间。各场景的检查范围、截图和结果说明见[测试指南](../tests/README.md)。

**翻译**都在 [`Translations.cs`](../mod/RingoMP/Translations.cs) 里，每种游戏语言一列。`tools\fontcheck.py` 会用各语言的游戏字体逐字检查，因为字体里没有的字在游戏里会直接显示不出来。欢迎母语玩家帮忙修正。

## 致谢

- [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core)：让这一切成为可能的 Mod 框架
- [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET)：Steam 接口绑定
- [Motion Twin](https://motion-twin.com/) 和 [Evil Empire](https://evilempire.games/)：做出了这么好的游戏

本项目从零编写，没有使用其他多人 Mod 的代码。

## 免责声明

这是非官方的粉丝项目，与 Motion Twin、Evil Empire 和 Playdigious 没有关联。仓库不包含任何游戏代码或资源，你需要自己拥有正版游戏。Mod 按“现状”提供，使用前请备份存档，详见 [LICENSE](../LICENSE)。
