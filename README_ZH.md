# CU Emotes

为 **Casualties: Unknown** 添加表情动作，联机时（配合 Casualties Together）其他玩家也能看到。

**在 Nexus Mods 下载：** https://www.nexusmods.com/scavprototype/mods/971

> 本说明为机器翻译，欢迎指正。

[English](README.md) · [Français](README_FR.md)

## 前置要求

- Casualties: Unknown 1.1.0（正式版）或试玩版，Windows 系统。
- BepInEx 5.4.23.5（Windows x64）：  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- CUCoreLib 1.1 或 1.2（Together 5.5.7 需要 1.2）：  
  https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll
- 仅联机需要：Casualties Together（所有玩家版本必须相同）：
  - 试玩版，Together 5.4.1 LTS：https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip
  - 正式版，Together 5.5.7：https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
- 联机时，所有玩家必须使用相同版本的 CU Emotes。

这些下载的分步帮助（Assets、注意事项、Nexus Mods）：见本文件末尾的附录。

## 安装

游戏关闭时：

1. 找到游戏文件夹：在 Steam 中右键点击游戏 > 管理 > 浏览本地文件。
   即包含 `CasualtiesUnknown.exe` 的文件夹。
2. 将 BepInEx 的 .zip 文件解压到游戏文件夹，启动一次游戏，然后关闭。
3. 将 `CUCoreLib.dll` 放入 `BepInEx\plugins\`。
4. 联机：打开 Together 的 .zip 文件，将其 `mod` 文件夹中的内容复制到
   游戏文件夹。
5. 打开 CU Emotes 的 .zip 文件，将 `CUEmotes` 文件夹复制到
   `BepInEx\plugins\`。

**卸载**：删除 `BepInEx\plugins\CUEmotes\` 和 `BepInEx\config\heuryus.cuemotes.cfg`。

## 检查安装

通过 Steam 启动游戏，开始一局，然后退出。与你的文件夹对比：

```
Casualties Unknown\                          (游戏文件夹)
├── CasualtiesUnknown.exe                    (游戏)
├── CasualtiesUnknown_Data\                  (游戏)
├── MonoBleedingEdge\                        (游戏)
├── UnityCrashHandler64.exe                  (游戏)
├── UnityPlayer.dll                          (游戏)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx, 启动时生成)
    ├── cache\                               (BepInEx + Together, 启动时生成)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx, 启动时生成)
    │   ├── CasualtiesMP.cfg                 (Together, 启动时生成)
    │   ├── CUCoreLib\                       (CUCoreLib, 启动时生成)
    │   ├── CUCoreLib.cfg                    (CUCoreLib, 启动时生成)
    │   └── heuryus.cuemotes.cfg             (CU Emotes, 启动时生成)
    ├── core\                                (BepInEx, 整个文件夹)
    │   ├── 0Harmony.dll, 0Harmony20.dll
    │   ├── BepInEx.dll, BepInEx.Harmony.dll, BepInEx.Preloader.dll
    │   ├── HarmonyXInterop.dll
    │   ├── Mono.Cecil.dll, Mono.Cecil.Mdb.dll, Mono.Cecil.Pdb.dll,
    │   │   Mono.Cecil.Rocks.dll
    │   ├── MonoMod.RuntimeDetour.dll, MonoMod.Utils.dll
    │   └── 0Harmony.xml, BepInEx.xml, BepInEx.Harmony.xml,
    │       BepInEx.Preloader.xml, MonoMod.RuntimeDetour.xml,
    │       MonoMod.Utils.xml
    ├── patchers\
    │   └── CT_AutoUpdateApplier.dll         (Together 5.4.1，仅试玩版)
    └── plugins\
        ├── CUCoreLib.dll                    (CUCoreLib)
        ├── Together\                        (Together, 整个文件夹)
        │   ├── CasualtiesMP.dll
        │   ├── Dedicated\                   (Together 5.5.7，仅正式版)
        │   ├── K4os.Compression.LZ4.dll
        │   ├── LiteEntitySystem.dll
        │   ├── LiteNetLib.dll
        │   ├── Multiupdater.dll             (Together 5.4.1，仅试玩版)
        │   ├── opus.dll
        │   ├── OpusSharp.Core.dll
        │   ├── RefMagic.dll
        │   ├── System.Runtime.CompilerServices.Unsafe.dll
        │   ├── TogetherSteamIo.dll          (Together 5.5.7，仅正式版)
        │   ├── com.rlabrecque.steamworks.net.dll  (Together 5.4.1，仅试玩版)
        │   └── steam_api64.dll              (Together 5.4.1，仅试玩版)
        └── CUEmotes\                        (CU Emotes, 整个文件夹)
            ├── CUEmotes.dll
            ├── LICENSE.txt, README.txt, README_FR.txt, README_ZH.txt
            ├── emotes\
            │   ├── applaudir.json
            │   ├── asseoir.json
            │   ├── calin.json
            │   ├── caresser.json
            │   ├── danse.json
            │   ├── ebrouer.json
            │   ├── groove.json
            │   ├── haussement.json
            │   ├── pouce.json
            │   ├── saluer.json
            │   ├── tailwag.json
            │   └── tope.json
            └── Locales\
                ├── EN-heuryus.cuemotes.json
                ├── fr-FR-heuryus.cuemotes.json
                └── zh-CN-heuryus.cuemotes.json
```

不联机时，没有 `Together` 文件夹、`CT_AutoUpdateApplier.dll` 和
`CasualtiesMP.cfg`。安装 Together 后，主菜单底部还会出现 MP 按钮。

## 使用方法

- **表情轮盘**：按住 **Y**，指向一个表情，松开 **Y**。按 **Esc** 或在中心松开即可取消。超过 12 个表情时，用鼠标滚轮翻页。可选的 **快速重播**：短按即可重播上一个表情（见设置）。
- **12 个表情**：挥手、竖大拇指、耸肩、鼓掌、跳个小舞、律动、摇尾巴、坐下、抖水，以及三个双人表情：摸头、拥抱、击掌。
- **循环表情**（鼓掌、跳个小舞、律动、摇尾巴）：会一直持续，直到你移动或在轮盘中再次选择它。
- **摇尾巴**：角色闭着眼睛摇尾巴，开始时叫两声（喘不过气时不会叫）。律动时尾巴也会摆动。
- **坐下**：一直坐着，直到你移动；坐下后耐力恢复速度翻倍（`SitRest` 设置，默认开启）。**抖水**：甩掉身上的水；浑身湿透时会让你干一些并消耗耐力；快干了时会有提示。没有毛的角色（Dune）在轮盘中的 **抖水** 显示为灰色。
- **双人表情**（摸头、拥抱、击掌）。选择后会发起邀请：你的头顶会出现一个图标，持续 8 秒，附近的玩家都能看到，同时会有提示让你等待。其他玩家 **右键点击图标** 或按 **U** 键即可接受。
  - **摸头**：你走到对方面前摸摸他的头，对方会闭上眼睛。
  - **拥抱**：你走到对方身边，两人相拥；较高的一方会稍微弯腰。拥抱会一直持续，直到其中一人移动。
  - **击掌**：发起邀请时你就会举起手；由对方走到你面前，然后击掌。
  - 任何一方移动、跳跃、攻击、扔东西或打开背包，都会随时停止动作。
  - 默认情况下，只有当另一名装有 CU Emotes 的玩家在你的游戏中时，它们才会出现在轮盘中（`HideCoopEmotes` 设置）。如果你仍然显示它们而没有人能接受，会提示“需要另一名玩家（联机）”。
- **台词**：挥手、拥抱、击掌以及被摸头时，角色有时会随机说一句短台词（“嗨！”“谢谢。”……），有时什么也不说。每位玩家各自随机：不同屏幕上的台词可能不同。
- **联机**：安装了本模组的其他玩家都能看到每个表情。当装有 CU Emotes 的好友加入你的游戏时，双人表情会出现在轮盘中。
- **语言**：英语、法语和简体中文，跟随游戏语言（默认英语）。
- **新版本提示**：当 Nexus Mods 上有更新的 CU Emotes 时，主菜单左下角会显示一条简短提示，持续 15 秒，每次启动游戏只显示一次，游戏中从不显示。检查通过 CUCoreLib 的公开版本列表进行；离线时不显示任何内容。

## 常见问题

- **`BepInEx\config\` 中没有 `heuryus.cuemotes.cfg`**：
  - 完全没有 `BepInEx\config` 文件夹：BepInEx 没有启动。请确认
    `winhttp.dll` 就在 `CasualtiesUnknown.exe` 旁边（不在子文件夹中）。
  - 否则：请确认 `CUEmotes` 文件夹直接位于 `BepInEx\plugins\` 中（不是
    `BepInEx\plugins\CUEmotes\CUEmotes\`），并且 `CUCoreLib.dll` 在
    `BepInEx\plugins\` 中。`BepInEx\LogOutput.log` 中应包含
    `Loading [CU Emotes 1.4.0]`。
- **主菜单中没有 MP 按钮**：
  - 请确认 `BepInEx\plugins\Together\` 存在，并且游戏是通过 Steam 启动的；
  - Together 可能被切换到了单人模式：`BepInEx\LogOutput.log` 中出现
    `Multiplayer Mod Self-Destruct activated` 表示已关闭。点击主菜单中的 MP
    图标按钮即可重新开启（游戏会重启）。
- **开局时出现“CU Emotes: different versions”**：有玩家使用了其他版本的
  CU Emotes。所有人安装同一个 CU Emotes .zip 文件；每个人的
  `BepInEx\LogOutput.log` 中都应显示 `Loading [CU Emotes 1.4.0]`。

## 已知限制

- **联机已在试玩版上测试**（Casualties Together 5.4.1，两名玩家）。**正式版仅测试了单人**：正式版的联机处于测试阶段。
- **Together 5.5.7 是为游戏 1.0.2 制作的**：在 1.1.0 上，读取联机存档可能会失败，直到 Together 更新（这不是 CU Emotes 的问题）。
- **未测试 3 名及以上玩家。**
- **角色**：已测试基础角色、Milky 和 Dune（单人模式下实际操控）。拥抱未在 Milky 与 Dune 之间测试。
- 使用替换手部的皮肤时，不会绘制竖起的大拇指（动作仍会播放）。
- **义肢**（正式版）：开发期间（1.0 之前）已在单人模式下测试前侧手臂装义肢，
  表情正常；也测试了截肢的手臂。1.0 之后未重新测试，未在联机中测试。
- 在某些状态下表情会被拒绝（在空中、倒地、昏迷、在水中、攀爬、缺少手臂等），原因会显示在屏幕底部。在空中时，表情最多会等待 1 秒直到落地。

## 可选：设置

游玩时无需修改。在游戏中：**选项 > “CU Emotes”标签页**；修改会立即生效。也可以用文本编辑器修改 `BepInEx\config\heuryus.cuemotes.cfg`，游戏运行时也可以：保存后会重新读取。（下面是文件中的设置名称；菜单中的标签为英文。）

| 分区 | 键 | 默认值 | 作用 |
|---|---|---|---|
| `[Wheel]` | `Key` | `Y` | 按住以打开轮盘的按键（`None` = 不使用轮盘） |
| `[Wheel]` | `QuickReplay` | `false` | `true` = 短按轮盘键重播上一个表情；按住该键打开轮盘 |
| `[Wheel]` | `HoldTime` | `0.5` | 开启 `QuickReplay` 时，按住多久（秒，0.15 到 1.5）才打开轮盘 |
| `[Wheel]` | `SlicesPerPage` | `12` | 轮盘每页最多显示的表情数（4 到 12）。从 1.2 或更早版本更新：你的文件里仍是 10，因为 BepInEx 会保留已有的值；改为 12，即可在一页中看到全部 12 个表情 |
| `[Wheel]` | `HideCoopEmotes` | `WhenNoPartner` | 只有当另一名装有 CU Emotes 的玩家在你的游戏中时，双人表情才会出现在轮盘中。`WithoutTogether` = 仅在没有 Casualties Together 时隐藏。`Never` = 始终显示 |
| `[Duo]` | `AcceptKey` | `U` | 接受双人表情邀请的备用按键 |
| `[Keys]` | `DirectKeys` | `true` | 允许使用表情的快捷键 |
| `[Gameplay]` | `SitRest` | `true` | 坐下后耐力恢复速度翻倍（联机时以房主的设置为准，对所有人生效）。默认开启：设为 `false` 即可关闭 |
| `[Gameplay]` | `NoAutoSit` | `false` | 角色静止 12 秒后不再自动坐下（“坐下”表情仍可使用） |
| `[Gameplay]` | `EffectMessages` | `true` | `false` 会隐藏“抖水”和“坐下”的小提示；拒绝原因的提示仍会显示 |
| `[Debug]` | `VerboseLog` | `false` | `true` 会在 `BepInEx\LogOutput.log` 中写入更多细节；报告问题时请开启 |
| `[Keys]` | 每个表情一个键 | `None` | 可选快捷键，例如 `saluer = J` |

`[Keys]` 分区中的表情名称：`saluer`（挥手）、`pouce`（竖大拇指）、`haussement`（耸肩）、`applaudir`（鼓掌）、`danse`（跳个小舞）、`caresser`（摸头）、`calin`（拥抱）、`tope`（击掌）、`asseoir`（坐下）、`ebrouer`（抖水）、`groove`（律动）、`tailwag`（摇尾巴）。

除 `VerboseLog` 和 `HotReload` 外，`[Debug]` 和 `[Network]` 分区用于开发（说明以“(Developer)”开头），请保持不变。

## 可选：创建表情

游玩时无需操作。复制 `emotes\` 中的一个文件，改一个新的 `id`，然后修改内容。主要字段：

- `id`：唯一名称（也用于 `[Keys]` 分区）。
- `nom`：显示名称，可以是一段文字，也可以按语言分别填写：`{ "EN": "Wave", "fr-FR": "Saluer de la main", "zh-CN": "挥手" }`。
- `duree`：时长（秒）。`boucle`：循环表情设为 `true`。
- `type`：`solo`（默认）或 `a_deux`（双人表情，向附近玩家发起）。
- `ordre`：在轮盘中的位置。`icone`：可选的 24×24 PNG 图标，放在 JSON 旁边。
- `chaines`：会动的身体部位（例如 `UpArmF > DownArmF > HandF`）及关键帧 `[时间, 角度]`。
- `phrases`（可选）：表情开始时随机说的台词，按语言填写：`{ "EN": ["Hi!", ""], "zh-CN": ["嗨！", ""] }`（`""` 表示不说话）。
- 1.4 新增（格式 1.1）：`Tail` 段可以让尾巴动起来，`sons` 可以播放声音（`[{ "t": 0.1, "son": "bark" }]`），`"yeuxFermes": true` 会闭上眼睛。参见 `tailwag.json` 和 [docs/FORMAT.md](docs/FORMAT.md)。CU Emotes 1.3 仍能加载这些文件，只是没有尾巴动作和声音。

**联机时，双方都必须拥有相同的 JSON 文件。** 如果对方没有该文件，对方只是看不到你的表情，不会报错。

你可以把自己的表情作为单独的模组分享（**表情包**）：一个只向 `BepInEx\plugins\CUEmotes\emotes\` 添加 JSON 文件的压缩包，并将 CU Emotes 列为前置。

## 可选：修改表情

表情是 `BepInEx\plugins\CUEmotes\emotes\` 中的 JSON 文件。角度在 `cles` 中（关键帧 `[时间, 角度]`）。要修改时长，请修改 `duree`，**并且**同时调整关键帧的时间（`cles`、`enveloppe`）：身体的动作由它们决定。
想在不重启游戏的情况下看到效果，请在设置的 `[Debug]` 分区中设置 `HotReload = true`（它和 `VerboseLog` 是 `[Debug]` 中仅有的供玩家修改的项），然后在游戏中按 **F5**。
联机时，另一位玩家也需要同样修改过的文件。

## 鸣谢

- **CUCoreLib**，作者 jimmyking9999999（LGPL-3.0）：必需，未包含在本模组中。https://github.com/jimmyking9999999/CUCoreLib
- **Casualties Together**，作者 creaturefeaturelarry（LGPL-2.1）：联机模组，未包含在本模组中；CU Emotes 不包含其任何代码。https://github.com/creaturefeaturelarry/casualties-together
- **CCLScavTemplate**，作者 jimmyking9999999：本模组最初使用的项目模板。
- 感谢 **vorpalvoid** 提出的建议和问题报告！
- **BepInEx** 和 **HarmonyX**。

## 关于 AI

由 heuryus 设计、测试和调整；代码在 Claude（Anthropic）的帮助下编写。中文翻译为机器翻译：欢迎指正（可以提交 issue 或在模组页面留言）。

## 从源码构建

需要 .NET SDK，以及安装了 BepInEx 和 CUCoreLib 的游戏。`mod\vars.targets` 会在常见的 Steam 文件夹中查找游戏（否则请设置 `ManualBaseGamePath`）。然后在 `mod\CUEmotes` 中执行：`dotnet build -c Release`。构建会检查每个表情 JSON，并把模组复制到游戏的 `BepInEx\plugins\CUEmotes` 中。

## 许可证

MIT © heuryus。见 [LICENSE](LICENSE)。

## 附录：下载前置组件的帮助

### BepInEx 5.4.23.5

1. 打开 5.4.23.5 版本的官方页面：  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. 向下滚动到“Assets”部分（如果已折叠，点击“Assets”展开）。
3. 点击 `BepInEx_win_x64_5.4.23.5.zip` 下载。  
   直接链接：https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

注意：

- “Source code (zip)”和“Source code (tar.gz)”是源代码，不是程序，
  不要下载。
- `BepInEx_win_x86_...` 是 32 位版本，游戏需要 x64。linux、macos 和
  Patcher 文件也不适用于 Windows。
- 版本列表页面顶部显示的是更新的版本（5.4.23.6 或更高）：请使用
  5.4.23.5，这些模组是用该版本测试的。
- BepInEx 6（6.0.0-pre、“Bleeding Edge”版本）无法与这些模组一起使用。

### CUCoreLib 1.1 或 1.2

1. 打开 CUCoreLib 的官方版本列表页面：  
   https://github.com/jimmyking9999999/CUCoreLib/releases
2. 找到“v1.2”版本（正式版使用 Together 5.5.7 时必需）：  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.2  
   在试玩版上，CU Emotes 是用“v1.1”测试的：  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.1
3. 在其“Assets”部分点击 `CUCoreLib.dll`（不需要 CUCoreLib.xml）。  
   直接链接（1.2）：https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll  
   直接链接（1.1）：https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.1/CUCoreLib.dll

注意：

- 列表顶部的“Nightly Build”（v1.2-alpha-nightly）是测试版，不要下载。
- 也不要下载 v1.0.7.2“Demo LTS”。

Nexus Mods 上也有（需免费账号）：https://www.nexusmods.com/scavprototype/mods/341

### Casualties Together（仅联机需要）

1. 打开 Casualties Together 的官方版本列表页面（无需账号）：  
   https://github.com/creaturefeaturelarry/casualties-together/releases
2. 找到对应你游戏的版本：
   - 试玩版：“Multiplayer mod 5.5.0”，其中包含试玩版文件（Together 5.4.1 LTS）：  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.0
   - 正式版：“Multiplayer mod 5.5.7”：  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.7
3. 在其“Assets”部分点击对应你游戏的文件：
   - 试玩版（Together 5.4.1 LTS）：`MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip`  
     直接链接：https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip  
   - 正式版（Together 5.5.7）：`MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip`  
     直接链接：https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
4. 打开下载的 .zip 文件，按照其中的 INSTALLATION.txt 安装。

注意：

- 页面顶部显示的是更新的版本（5.5.8 或更高）：CU Emotes 是用 5.5.7 测试的，
  并且所有玩家必须使用相同版本。
- 没有单独的“5.4.1”版本：试玩版文件在 5.5.0 版本中。
- 不要下载 5.4.0 的文件（旧版本），也不要下载旧的
  `krokosha-multiplayer-mod-5.4.1.xx.zip`：虽然名字里有“5.4.1”，它们是 1.x 版本。
- “Source code (zip)”和“Source code (tar.gz)”不是模组。
- 其 INSTALLATION.txt 提到了 `steam_appid.txt` 和
  `patchers\autoupdater_patcher.dll`：5.4.1 的 .zip 文件中没有这两个文件，
  这是正常的（补丁文件名为 `CT_AutoUpdateApplier.dll`）。

检查：通过 Steam 启动游戏，主菜单底部应出现 MP 按钮。

Nexus Mods 上也有（需免费账号）：https://www.nexusmods.com/scavprototype/mods/67

在“Files”标签页中选择对应你游戏的文件，点击“Manual download”（不要点
“Mod manager download”），然后点击“Slow download”。
