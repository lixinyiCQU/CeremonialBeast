# Ceremonial Beast：AI Agent 交接 README

审计日期：2026-11-16。读者：接手项目的开发者及其 AI Agent。

下一阶段目标是完善仪式兽的动作、音效、特效和动画衔接，并逐步建立程序化、可重复的开发与验证流程。本次交接仅编写文档，未实现下文提出的方案。不要把“建议”“待验证”当成已存在的功能或已复现的 Bug。

## 1. 接手时先做这些事

1. 阅读本文、[中文说明](README.zh-CN.md)、`CeremonialBeast.csproj` 和 `CeremonialBeast.json`。
2. 执行 `git status --short`、`git diff --stat`、`git diff --cached --stat`，确认工作区与暂存区。禁止覆盖或顺带提交既有改动。
3. 检查本机游戏 `release_info.json`、参考目录 `reference-version.json`、NuGet 依赖及实际启用的 Mod，确认版本一致。
4. 按第 4 节阅读动画代码。先复现一个具体场景，记录触发器、角色状态和日志，再提出最小修改。
5. 先提交可复现步骤和预期衔接，再实现一个动作闭环。不要第一天就迁移框架、批量改模型名或重写所有卡牌。

本文件是人工交接入口，并非自动加载的 `AGENTS.md`。新人应在首次任务中明确要求 Agent 先读本文。若以后添加自动加载的 Agent 指令，可链接本文，避免维护两份相互矛盾的规则。

## 2. 当前基线和目录

| 项目 | 审计时实况 |
| --- | --- |
| 仓库 | https://github.com/lixinyiCQU/CeremonialBeast |
| 本地分支 / 交接前 HEAD | `main` / `13a13ec`，历史提交标题为 prepare v0.2.0 |
| 工作区 Mod 清单版本 | `v0.1.1`；最低游戏版本 `0.113.0` |
| 实际安装 / 参考游戏 | `v0.113.1`，commit `d09d48e5` |
| 工程 | Godot.NET.Sdk 4.5.1、目标 net9.0、Harmony |
| 编译依赖 | BaseLib 3.4.8；ModAnalyzers 0.1.9；Publicizer 2.3.0，Publicize 项当前关闭 |
| RitsuLib | 当前 csproj 和 Mod 清单均未声明；不是本项目已接入的依赖 |
| 初始化 | `CeremonialBeastCode/MainFile.cs` 中的 ModInitializer 与 Harmony.PatchAll |
| 本地化 | `CeremonialBeast/localization/zhs`、`eng` |
| 已有自动测试 / CI | 仓库中未发现 tests 或 .github/workflows；不要声称已有自动回归 |
| 创意工坊条目 | `3799429147`，https://steamcommunity.com/sharedfiles/filedetails/?id=3799429147 |

历史提交标题、工作区清单版本和工坊版本不一定一致；不得根据标题自行把版本改为 v0.2.0。以当前文件及实际发布记录核对。

审计时还有暂存及未暂存的资源、特效和兼容修改，部分动画实现不在上述 HEAD 中。**只有提交这篇 README，并不能让一个全新 clone 获得这些工作区修改。** 移交代码前，负责人需逐项审核这些改动，另作功能提交或完整工作区备份；本交接提交不替负责人接受这些变更。

本机目录关系：

```text
E:/Project/1-SlayTheSpire2Modding/
  1-Ceremonial Beast Mod/       <- 本 Git 仓库
    CeremonialBeastCode/        <- C# 源码
    CeremonialBeast/            <- Mod 资源、本地化、场景
    README.agent.md
  2-STS2 Mod Tools/             <- Godot、GDRE、maintenance 脚本
  3-STS2 Resource&SRC/          <- 当前游戏反编译源码和资源
  audit/                       <- 本机目录清理报告、保全文件
```

兄弟目录不随本仓库 Git clone 分发。`.godot`、构建产物、`Directory.Build.props` 和本地工具通常被忽略。换机器后需要重新配置，不能照抄 E 盘路径。

本机默认游戏路径为 `C:/Program Files (x86)/Steam/steamapps/common/Slay the Spire 2`。游戏参考只保留最新一版，版本及 DLL/PCK SHA-256 见兄弟目录 `3-STS2 Resource&SRC/reference-version.json`。参考工程存在源路径占位文件，不等同于官方原始开发仓库。

## 3. 玩法与稳定契约

仪式兽目前初始生命 86、金币 99。核心围绕 Plow、Ringing、附魔及专属内容组织，模块位于 `Cards/`、`Powers/`、`Enchantments/`、`Managers/`、`Relics/`、`Potions/`。

`Cards/CeremonialBeastCard.cs` 封装 Ringing 的可打出规则和动画调度，`OnPlay` 是 sealed；具体卡牌实现 `OnPlayCard`。`Managers/` 通过 BaseLib 的 `CustomSingletonModel` 参与战斗钩子。修改动画时不得改变卡牌消耗、伤害、层数或联机选择顺序，除非任务明确要求。

`Patches/LegacyModelIdPatch.cs` 保存旧 ID 到现有模型的映射，例如旧 Rampage 对应当前 `Cards/Plow.cs`。模型类名、ID、存档和本地化 key 之间存在联系，不能为“名字更漂亮”随意重命名。卡图通常按 `Id.Entry.RemovePrefix().ToLowerInvariant()` 动态定位；只搜索字符串无法证明某图片未使用。

## 4. 动画架构：建议阅读顺序

| 文件 | 负责什么 |
| --- | --- |
| `Character/CeremonialBeast.cs` | 角色资产入口、官方战斗场景加载、镜像缩放、动画状态机、状态特效 Attach |
| `Cards/CeremonialBeastCard.cs` | Ringing 标签应用时机、能力牌 Cast、Plow 起手/收尾、恢复 Ringing 姿态 |
| `Cards/Plow.cs` | 横冲直撞的伤害、能力效果、速度线、模糊、震屏、线爆与顿帧 |
| `Powers/RingingPower.cs` | 其他来源进入 Ringing、退出姿态、回合结束移除 |
| `Character/BeastStatusVfx.cs` | 形态法阵、低血量鹿头、Shader 裁切、0.1 秒状态轮询 |
| `Patches/PlayerPlowTargetsPatch.cs` | 官方冲撞目标骨骼点的本地/全局坐标转换、玩家死亡粒子变换 |
| `Patches/SurroundedPowerPatch.cs` | 帝皇蟹等包围场景的左右翻转 |
| `Patches/CharacterDeathSfxPatch.cs` | 玩家死亡音效替换；不负责死亡结算 |
| `Patches/StaticMerchantCharacterPatch.cs` | 静态商店视觉兼容，当前影响范围需回归检查 |
| `CeremonialBeast/scenes/character/*.tscn` | 商店和火堆静态展示，根节点附着官方类型脚本 |

以上 C# 路径均相对 `CeremonialBeastCode/`。打开官方参考时，优先对照 `src/Core/Models/Monsters/CeremonialBeast.cs`、`Animation/CreatureAnimator.cs`、`Animation/AnimState.cs`、`Commands/CreatureCmd.cs`、`Commands/Builders/AttackCommand.cs` 和 `Nodes/Vfx/NCeremonialBeastVfx.cs`。

### 当前资源与状态

战斗视觉加载 `res://scenes/creature_visuals/ceremonial_beast.tscn`。官方骨骼位于 `res://animations/monsters/ceremonial_beast/`，由 `.skel`、`.atlas`、`.png` 和 `_skel_data.tres` 组成。角色使用 `Visuals.Scale=(-0.45,0.45)`，补充 `FormVfx` 容器。

| 命令触发器 | 骨骼 clip | 当前衔接 |
| --- | --- | --- |
| 初始状态 | `idle_loop` | 循环 |
| Attack | `attack` | 回 idle_loop |
| Cast | `shrill` | 回 idle_loop |
| Hit / PlowHit | `hurt` | 回 idle_loop |
| Stun | `stun` | 进入 stun_loop |
| Ringing 待机 | `stun_loop` | 循环，代表本 Mod 的 Ringing 姿态 |
| Unstun | `wake_up` | 回 idle_loop |
| Plow / PlowCharge | `plow` | 等 EndPlow |
| EndPlow | `plow_end` | 回 idle_loop，卡牌收尾还可能触发 Stun |
| Dead | `die` | 终止动作 |
| PlowDead | `plow_end_die` | 已注册，项目中未找到调用者 |

`Attack` 是触发器，`attack` 是骨骼 clip，二者不是文件名。`StampMove`、`StompMove`、`CrushMove` 在官方仪式兽中复用 `attack`，不能假设存在同名独立 clip。

当前 `EndPlow` **已注册为全局触发器**。`CeremonialBeastCard` **已读取 `GetCurrentAnimationDuration()`**，缺少时回退 0.65 秒；`Plow.cs` **已根据朝向调整速度线与径向模糊**。旧对话中“只有局部 EndPlow”“固定 0.65”“方向写死”的描述不能直接当作当前缺陷。

### 当前出牌时序

```text
带 Ringing 标签：施加能力 -> 卡牌动作/效果 -> Stun -> stun_loop
其他来源施加 Ringing：RingingPower.AfterApplied -> Stun
移除 Ringing：AfterRemoved -> Unstun -> wake_up -> idle_loop

横冲直撞：Plow/SFX -> 起手等待 -> 速度线/命中特效
  -> DamageCmd（WithNoAttackerAnim）-> Plow/Plating 效果
  -> EndPlow/SFX -> 等当前动画时长 -> 若仍 Ringing，Stun -> stun_loop
```

普通攻击通常由 `DamageCmd.Attack(...).FromCard(...)` 自动触发 Attack。手动播放动作后，要检查是否需 `WithNoAttackerAnim()`，避免第二条路径覆盖第一条。

官方动画器先处理全局分支，后处理当前状态分支；`HasTrigger()` 只检查全局分支。条件后继会在排入播放队列时求值，并非每帧持续检查能力。读取 clip 时长也不等于等待“当前动作成功完成”，还涉及已播放时间、播放速度、快速模式和中断。

### 新一轮应验证的风险

这些是静态审计发现的待验证项，本轮没有进入战斗复现：

| 优先级 | 风险 | 先收集什么证据 |
| --- | --- | --- |
| P0 | 官方 `NCeremonialBeastVfx` 实现 IDeathDelayer，等待死亡粒子结束；缺事件或中断可能影响收尾 | 死亡 clip、deathParticles 事件、Finished 信号、DelayTask 与胜负结算日志 |
| P1 | Hit/Attack/Cast 的后继仍为普通 idle，Ringing 主要靠出牌末尾重播 Stun 恢复 | Ringing 受击及连续出牌的逐段状态记录 |
| P1 | Plow 收尾虽然读取时长，仍可能因中断、快进或战斗结束出现时序差异 | 当前 clip、总时长、剩余时长、取消/战斗结束时刻 |
| P1 | PlowDead 无显式调用，常规 Dead 总走 die | 冲撞途中死亡是否应该使用专用 clip，及其完成信号 |
| P2 | BeastStatusVfx.Attach 重复调用时可能重复创建 Timer/视觉节点 | 重建视觉、读档、切房后节点数量和是否正确释放 |
| P2 | StaticMerchantCharacterPatch 根据首子节点类型跳过所有非 Spine 商店逻辑 | 对原版角色和其他 Mod 商店的影响 |
| P2 | 能力牌手动 ShrillSfx，加上 TriggerAnim 自动角色音效路径，可能叠音 | 实际播放事件与继承的 CustomCastSfx/CustomAttackSfx |

不要用“删掉死亡等待”“吞掉异常”“强制设置已结束”掩盖死亡卡住。优先保证取消、节点释放及失败回退可结束，且只影响本角色。

## 5. 对公开项目的审计与启发

本轮抽样审阅 8 个公开仓库的相关源文件、场景或构建脚本，不是穷尽社区或进行安全认证。下面链接固定到本次看到的 commit，避免默认分支以后变化。公开可读不自动等于有权复制代码或美术；BaseLib、RitsuLib、Alchemist、SimplifiedVisuals 元数据标为 MIT，其余样本的复用许可需另查。

### 5.1 BaseLib：现有依赖已经覆盖很多动画需求

实际 NuGet 3.4.8 的 nuspec 指向 commit `0f12dc5512bd48ff502d84d51dcc475239564ce8`。其 [CustomAnimation](https://github.com/Alchyr/BaseLib-StS2/blob/0f12dc5512bd48ff502d84d51dcc475239564ce8/Utils/CustomAnimation.cs) 寻找 AnimationTree、AnimationPlayer 和 AnimatedSprite2D；[CustomAnimationPatch](https://github.com/Alchyr/BaseLib-StS2/blob/0f12dc5512bd48ff502d84d51dcc475239564ce8/Patches/UI/CustomAnimationPatch.cs) 处理非 Spine 触发及有界、可取消的死亡等待。

启发：商店/火堆轻微呼吸或静态帧序列可先用 Godot 原生节点试验；不必为每个简单效果立即增加框架。但该非 Spine 路由不能自动替代本项目已有的 Spine 状态机。另审阅默认分支快照 `6fc4adb72556f2f30a57e540dbe7722ce0827aa8` 的 NCreatureVisualsFactory，可学习必要挂点补齐；API 签名仍以安装包为准。

### 5.2 RitsuLib：可选的视觉后端与兼容工具

名称是 **RitsuLib**，仓库为 BAKAOLC/STS2-RitsuLib；文档中的包名为 `STS2.RitsuLib`，不是用户口述的 RitusLib。快照 `12976e831495e505380b924e680dfbcc6f5cca01` 的 [视觉指南](https://github.com/BAKAOLC/STS2-RitsuLib/blob/12976e831495e505380b924e680dfbcc6f5cca01/docs/pages/guide/creature-visuals-and-animation.md) 提供 AssetProfile、VisualCueSet、程序化节点和显式状态机的接入路径。源代码的 IAnimationBackend 区分 HasAnimation/Play/Queue，IAnimationTimingProvider 区分时长与剩余时间。

其 [兼容诊断指南](https://github.com/BAKAOLC/STS2-RitsuLib/blob/12976e831495e505380b924e680dfbcc6f5cca01/docs/pages/guide/diagnostics-and-compatibility.md) 要求匹配游戏 API 分支，并指出 debug compatibility 的自动回退不能充当发布时的正确实现。调试日志查看器可以辅助诊断，使用时不要把带访问 token 的 URL 写进提交。

启发：若确需统一 Spine、AnimationPlayer、世界场景和帧序列，可做小范围 RitsuLib 技术试验。先核实与 v0.113.1 对应的包、实际 API 和 BaseLib 共存行为。当前项目仍使用 BaseLib；不要把 RitsuLib 的 profile/override 直接粘贴进 PlaceholderCharacterModel。

### 5.3 ModTemplate：借鉴项目边界，不照抄浮动版本

[角色模板 csproj](https://github.com/Alchyr/ModTemplate-StS2/blob/48151e01a97be713286f27c7f00511d4dc1cacec/content/CharacterModTemplate/CharMod.csproj) 展示 Godot/.NET、本地游戏路径、编译复制和 PCK 发布分离。这是本项目既有布局的近亲。

启发：明确“代码构建”和“资源打包”的区别；保留依赖版本锁定。模板中的浮动版本和自动改清单做法不应未经评估直接带入现有项目。

### 5.4 Alchemist：把视觉、兼容和内容一致性分开

快照 `e915aa98508dfa91a42df309539e529454bebde4` 的 [AlchemistVisuals](https://github.com/sethmcleod/sts2-the-alchemist/blob/e915aa98508dfa91a42df309539e529454bebde4/AlchemistCode/Character/AlchemistVisuals.cs) 集中加载骨骼、解析可用 clip、建立 Bounds/FormVfx 等挂点，并用独立于跑局种子的随机源安排装饰动画；[动画兼容文件](https://github.com/sethmcleod/sts2-the-alchemist/blob/e915aa98508dfa91a42df309539e529454bebde4/AlchemistCode/Compat/AlchemistAnimatorCompat.cs) 隔离 public 分支的状态机签名。

其 [lint 工作流](https://github.com/sethmcleod/sts2-the-alchemist/blob/e915aa98508dfa91a42df309539e529454bebde4/.github/workflows/lint.yml) 调用 scripts/lint_sync.py 检查代码、CSV 和本地化同步。

启发：优先集中 clip/资源验证与必要的兼容边界，装饰随机不得改变战斗 RNG。当前仓库没有权威设计 CSV，先做源码、ID、本地化、资产四方检查，不能直接套用对方 CSV。该样本的 main 旧签名不能直接用于本项目 beta API。

### 5.5 MeiLin：序列协调、桥接和测试值得拆开看

快照 `00931da8035cf5b7f1d6cbdd728dd6a88cd4d652` 的 [MeiLinBattleAnimationService](https://github.com/happyone13/MeiLinMod-sts2/blob/00931da8035cf5b7f1d6cbdd728dd6a88cd4d652/MeiLinModCode/Character/MeiLinBattleAnimationService.cs) 把多段攻击命令、目标和中止管理集中；GodotScripts/Character/MeilinCharacterAnimBridge.cs 对命令名与骨骼名做映射。

[测试工程](https://github.com/happyone13/MeiLinMod-sts2/blob/00931da8035cf5b7f1d6cbdd728dd6a88cd4d652/tests/MeiLinMod.Tests/MeiLinMod.Tests.csproj) 使用 TestTheSpire，OptionalCombatAnimationPatchTests.cs 检查补丁目标及动作归位约束；其中部分断言只是源码字符串检查，不能证明视觉效果正确。

启发：多段攻击与回位应有清楚的开始/完成/中止语义。但不要照搬单个静态全局活动序列：联机需要按角色实例隔离。该测试配置含旧游戏目标和显式禁用 BaseLib，本项目不能直接照搬依赖组合或假定其测试兼容当前版本。

### 5.6 The Engineer：3D 到 2D 是可行备选

快照 `16cd2e7f9432b3970b5495baf2050621ca7ae297` 的 [engineer_character.tscn](https://github.com/r2Nexus/The-Engineer/blob/16cd2e7f9432b3970b5495baf2050621ca7ae297/TheEngineer/scenes/model/engineer/engineer_character.tscn) 使用 SubViewport 承载 3D；character_view.tscn 内以 AnimationTree 管理 attack/cast/hurt/die/idle。

启发：若以后明确转向 Blender/3D 美术路线，游戏的 2D 角色展示并不限制底层只能用 Spine。当前仪式兽已有官方骨骼，不建议为了程序化而改用 3D；建模、光照、透明与性能验证的成本仍存在。

### 5.7 SimplifiedVisuals：视觉强度可选，不能影响玩法

快照 `e85eb5be111528d7ac115d310be91daf7907a2e8` 的 [CombatEffects 补丁](https://github.com/exscape/SimplifiedVisuals/blob/e85eb5be111528d7ac115d310be91daf7907a2e8/Patches/CombatEffects.cs) 可独立关闭径向模糊等效果，并对部分效果降低亮度。

启发：仪式兽震屏、顿帧、速度线、光效可逐步提供强度选项；任何关闭选项都必须保持伤害和回合推进一致。还要测试其他视觉 Mod 禁用 NRadialBlurVfx 时，我们的流程不会等待一个永远不会发生的视觉事件。

### 5.8 Downfall：自动化应分层

快照 `615d4f9e2583f5aa280392bd77f8c577efb88dbb` 的 [UnitTests 工程](https://github.com/lamali292/Downfall/blob/615d4f9e2583f5aa280392bd77f8c577efb88dbb/UnitTests/Downfall.UnitTests.csproj) 只链接纯逻辑源码，不依赖游戏；[build/test.ps1](https://github.com/lamali292/Downfall/blob/615d4f9e2583f5aa280392bd77f8c577efb88dbb/build/test.ps1) 在游戏内以固定场景运行测试并输出 JSON；[publish 工作流](https://github.com/lamali292/Downfall/blob/615d4f9e2583f5aa280392bd77f8c577efb88dbb/.github/workflows/publish.yml) 按输入哈希区分代码构建、资源导入和 PCK 缓存。

启发：先建立廉价静态检查，再测试纯决策，最后做游戏集成及视觉验收。借鉴分层和可重复结果，不把多角色/多分支的整套工程搬进单角色 Mod。其资源链接脚本含 Junction 和强制删除分支，不直接在本仓库执行。

## 6. 技术选择建议

优先路线：**继续复用官方骨骼 + BaseLib，先做好状态衔接、诊断和回归；需要多个视觉后端时再验证 RitsuLib。**

| 需求 | 优先做法 | 何时升级 |
| --- | --- | --- |
| 现有官方攻击/冲撞衔接 | 当前 CreatureAnimator、MegaSprite 与官方事件 | 当前接口确实无法表达动作或取消时 |
| 商店/火堆轻微呼吸 | Godot AnimationPlayer/Tween，保留官方根节点契约 | 需要跨场景统一状态机时评估 RitsuLib |
| 新的 VFX 组合 | 基于现有资源的代码装配与集中参数 | 多个真实调用者出现后再抽公共序列 |
| 全新骨骼 clip | 美术/动画师提供兼容骨骼导出，再接状态机 | PNG 改名或新增 C# 常量不会产生新动作 |
| 可编排动作规范 | 小型 JSON 清单 + 资源/触发器验证 | 多个动作稳定后再考虑生成代码 |
| 联机视觉 | 每个 Creature/visuals 独立状态，玩法使用确定性逻辑 | 不用全局队列共享所有角色 |

采用 RitsuLib 前做单动作试验：一个角色实例、一个攻击、受击中断、死亡、房间切换和双人实例。核实依赖清单和加载顺序，记录补丁目标。一个动作只能有一个权威播放入口；不能让 BaseLib、原版 Animator 和 Ritsu 状态机同时抢同一轨道。

程序化适合做节点生成、参数组合、命中事件、音效编排、镜头效果和自动检查。制作全新肢体关键帧仍需要动画资产及兼容的 Spine 导出；如果没有可编辑源工程，不应假定仅凭 `.skel` 可以无损回到原制作状态。

## 7. 建议的下一阶段交付顺序

以下均为待开发计划，不是本次已完成项。每一阶段应能独立回退和验收。

| 阶段 | 最小交付 | 完成条件 |
| --- | --- | --- |
| A：复现基线 | 一份固定场景清单和动作事件日志 | 可重复看见普通攻击、Ringing 受击、Plow 收尾、死亡四条链 |
| B：单动作闭环 | 先统一一个动作的进入、命中、完成、中断、回待机 | 连续出牌/死亡/快进均能结束，玩法结果与原实现一致 |
| C：程序化规范 | clip、trigger、时长策略、SFX、方向和回退的清单 | 启动时发现缺失资源；缺动画可回退，缺玩法钩子必须报错 |
| D：最小模块划分 | 仅按实际需要分出视觉构建、状态机、动作编排 | 不再在多处重复控制同一动作；不预建庞大框架 |
| E：自动化验证 | 静态资产检查 + 纯逻辑测试 + 游戏内场景结果 | 可一次运行并返回非零失败码与结构化结果 |
| F：逐步美化 | 房间动画、音效统一、特效强度选项 | 低配/特效关闭/联机时仍不影响战斗推进 |

动作规范至少记录：动作 ID、触发器、clip、是否循环、命中时机、结束策略、取消条件、返回姿态、SFX、VFX、方向源和超时回退。动画完成事件只处理视觉收尾，不成为联机伤害的独立权威来源。

计时优先顺序建议：可靠的当前动作完成/中断通知，或剩余时长；再使用经过验证的时长策略。所有等待必须有生命周期退出方式，超时只结束视觉等待，不能悄悄补打伤害或跳过伤害。

## 8. 自动化和验收：先小后大

### 静态检查，不启动游戏

- 解析中英 JSON，检查重复 key、缺 key，以及动态变量名和模型是否对应。
- 依据模型 ID 生成规则核对卡图/能力图标；同时核查显式覆盖和 LegacyModelIdPatch，不用单次字符串搜索判断资源可删。
- 校验 tscn 的根节点脚本和必要挂点；检查 Mod 资源在 PCK 内，官方 res 路径在目标游戏内存在。
- 验证触发器到 clip 的映射。Spine 二进制 clip 清单通过实际运行时/兼容工具读取，不能把二进制字符串搜索当成完整解析器。
- 检查依赖版本和 Harmony 方法重载，记录必要 patch 失败。不要让任意 catch 把加载错误变成静默成功。

本项目尚未实现这些检查。以后新增脚本时应提供非零失败退出码、明确文件/模型名和少量人工维护的例外，不自动改平衡数值。

### 三层测试

1. 纯逻辑：状态到返回姿态、方向、优先级、重复事件幂等。尽量无 Godot/游戏依赖。
2. 游戏集成：固定种子、目标和卡牌，断言伤害、层数、牌堆、回合推进及等待能结束。TestTheSpire 或 Downfall 式游戏内 runner 先做兼容试验，不假设已安装即可使用。
3. 图形验收：实际带渲染的游戏录屏/截图，核对姿态、命中帧、左右朝向和音效；headless 成功不证明画面正确，源码字符串断言也不证明动画完成。

建议最小回归表：

| 场景 | 通过标准 |
| --- | --- |
| 普通 Attack / Cast | 只播放一次目标动作，命中时机合理 |
| 多来源进入/退出 Ringing | 姿态与实际能力一致；无延迟回调把已退出角色拉回 Stun |
| Ringing 受击后继续出牌 | 回到期望姿态，无普通 idle 的长期残留 |
| 连续 Plow / 多段攻击 | 每段正确，角色最终归位，无队列串到下一张牌 |
| 冲撞期间死亡、最后一个敌人死亡 | 死亡/胜利能结算，没有永久等待粒子 |
| 包围向左/向右 | 骨骼目标点、速度线、模糊、命中特效方向一致 |
| 形态和低血量切换 | 单独/叠加/移除/读档均正确；无重复 Timer 和残留节点 |
| 商店/火堆进入及读档 | 可见、点击框/气泡正确，不影响其他角色 |
| 普通速度/快速模式 | 伤害和层数一致，动画能完成或合理跳过 |
| 两名玩家同时行动 | 动作状态不共享、不串目标；结果同步 |
| 关闭模糊/震屏等可选 VFX | 玩法和结算仍正常 |
| 最小依赖与兼容组合 | 先游戏+BaseLib+本 Mod，再单独加入 RitsuLib/其他视觉 Mod |

测试日志建议记录：游戏版本、依赖版本、场景种子、角色实例/玩家、动作序号、trigger、clip、Ringing/存活状态、开始/命中/中断/结束、超时和节点释放。视觉装饰使用独立随机源；玩法随机只能走游戏的确定性 RNG。

## 9. 构建、打包和发布边界

当前 `dotnet build` 会自动复制 DLL/PDB/清单到游戏 mods；`dotnet publish` 还会调用 Godot 导出 PCK。执行命令前明确是否要更新正在使用的游戏安装。

在未来获得构建授权后，可先从仓库目录执行隔离输出构建：

```powershell
$checkMods = Join-Path ([IO.Path]::GetTempPath()) 'CeremonialBeast-agent-check/mods/'
dotnet build CeremonialBeast.csproj -c Release "-p:ModsPath=$checkMods"
dotnet publish CeremonialBeast.csproj -c Release "-p:ModsPath=$checkMods"
```

明确指定 csproj，避免当前解决方案没有 Release 配置的问题。这只隔离输出复制目标，构建仍会恢复依赖并生成 `.godot` 等缓存，publish 会运行 Godot。

`GodotPublish` 当前使用 `ContinueOnError="WarnAndContinue"`。所以进程或 C# 构建成功不代表资源导出成功：检查完整日志、PCK 更新时间/体积及所需资源是否真的在包内，并在游戏内验证。

`BasicExport` 使用 all_resources。以后加入测试、开发插件、临时官方资源链接时，要正确排除它们；`.gitignore` 不负责 Godot 打包。不要把整套反编译游戏资源或游戏 DLL 提交、打包到 Mod 中。

本机维护脚本 `../2-STS2 Mod Tools/maintenance/Refresh-GameReference.ps1` 会恢复并替换官方参考、清缓存，属于有写入和删除行为的维护工具，不是只读审计命令。需要更新参考时先核对参数并关闭相应 Godot 窗口。

CI 可先做无需游戏 DLL 的静态检查和纯逻辑测试。需要游戏的构建和集成测试应使用有合法本地安装的受控环境；不要假设普通公共 runner 自带游戏与 Steam。

工坊更新应上传 DLL、PCK、清单到已有条目，校验依赖、版本、内容哈希和更新说明。发布需要当前任务的授权；本文和历史“曾上传”记录不构成后续自动发布授权。

## 10. 给接手 Agent 的工作约束

- 当前代码和本机匹配的 DLL/参考源码优先于旧对话、旧截图或别人的默认分支示例。每次报告写清“源码确认 / 实机复现 / 推断 / 未验证”。
- 先沿调用链查证，再修改共享入口。优先现有 API、Godot 节点和少量辅助函数；多个真实调用者存在时再抽象。
- 技术框架迁移、模型重命名、数值平衡和视觉调整分开提交。不要把 RitsuLib 接入当成本轮自动完成的决定。
- 保留官方动画事件和必要节点契约；尤其是冲撞定位点、死亡粒子完成信号及 FormVfx。不要让装饰效果控制战斗能否结束。
- 按 Creature/visuals 管理会话，处理取消、死亡、节点释放和重复注册。不能拿单机下有效的静态全局活动状态直接支持联机。
- 脚本变更用结构化数据和明确目标路径。不要顺带递归清理工作区、Git 历史或用户存档。
- 每项实现给出最小可运行检查和实机验证结果；没有运行就写“未运行”，不要把过去的编译成功说成当前代码已验证。
- 本次仅审计公开源文件，没有编译或运行第三方仓库，也未在当前文档任务中重新构建本 Mod。

## 11. 可直接交给下一位 Agent 的首轮任务

> 先阅读 README.agent.md，并检查当前工作区与实际依赖。保持玩法和资产不变，为普通攻击、Ringing 受击、连续 Plow、冲撞途中死亡建立可复现步骤，输出当前/预期状态衔接与最小回归清单。验证本机 BaseLib 3.4.8 和游戏 v0.113.1 的实际动画完成、中断及死亡等待 API。先不要迁移 RitsuLib，不发布工坊。需要实现时，先选一个动作完成进入、命中、取消、收尾、返回姿态的闭环，再扩展。

每次交付应包含：目标、实际变更文件、复现步骤、验证结果、已知限制，以及下一项可独立完成的工作。更新本文中的“当前实况”，并把仍未执行的计划继续标为计划。
