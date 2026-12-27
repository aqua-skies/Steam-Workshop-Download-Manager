# C5-6 评估：record init setter 防御拷贝"绕过"——两修复路线对比

- **任务**：C5-6（core 域，wave_2.1）。评估"record 的 init setter 绕过防御拷贝"问题的两种修复路线，产出对比表+三项评估原始数据+推荐路线。
- **模式**：**只读评估，本波不落任何产品代码**（captain 裁定）。
- **评估范围**：swdm2/src（分析）+ swdm2/tests（参照）。唯一产出文件=本文档。
- **评估时间**：2026-10-10 20:30–21:00。
- **裁决归属**：本文推荐路线仅供参考，最终裁决归 core-lead / captain。

---

## 0. 结论摘要

| 项 | 结论 |
|---|---|
| 威胁模型 | **0 处真实威胁**（35 处构造调用点逐一判定；新闻 Tags 在 src 全仓零赋值；价格路径 PriceSnapshot **无集合字段**，结构性不可能构成集合威胁） |
| with 表达式实际调用 | core 四 record 的 with **集合属性修改 = 0 次**（src 侧对四 record 的 with 调用=0；tests 仅 3 处标量 with + 3 处 `with {}` 空克隆缓存拷贝） |
| 路线②真实成本 | 受影响属性 **4 个**；调用方改造点 **7 处**（src **0** 处）；**关键技术发现：record 的 copy ctor 无法被"私有 init setter"拦截**——路线②要真正消灭绕过必须同时放弃 record 改 class，成本远超表面估计 |
| **推荐路线** | **路线①（承认 record 原生 with 语义）**，附一个可选的低成本加固（集合属性类型改不可变集合）。理由见 §6 |

---

## 1. 问题技术机理（精确化——评估前提）

任务背景的表述"record 的 copy constructor（with 表达式）不经 init setter"是**正确的**，但需要分三层精确化，否则两路线的成本核算都会错：

C# record 的 `with` 表达式机制 = 合成 copy constructor（MemberwiseClone 语义）+ **仅对 with 中显式指定的成员**调用其 init setter；**未指定的成员是字段级引用复制，完全不经 init setter**。因此：

| 注入路径 | GameInfo / WorkshopItem / CollectionDetails | NewsItem（L5 修债示范） |
|---|---|---|
| ① ctor 主构造 | 拷贝（`.ToArray()`）✅ | 拷贝 ✅ |
| ② 对象初始化器 `new T { Prop = list }`（经 init setter） | **不拷贝**（auto-property init，直接存外部引用）❌ 真实缺口 | 拷贝（自定义 init `value.ToArray()`，NewsItem.cs:43）✅ |
| ③ `with { }` 空克隆（不经任何 init setter） | 引用共享 ❌ 纯理论 | 引用共享 ❌ 纯理论 |
| ④ `with { Prop = list }`（经 init setter） | **不拷贝** ❌ 纯理论（无人用） | 拷贝 ✅ |

**关键澄清**：
- 路径 ② 对 GameInfo/WorkshopItem/CollectionDetails 是**现存真实缺口**（auto init property 不做防御拷贝），不是"理论绕过"。
- 路径 ③④ 是"copy ctor 绕过 init setter"的真正含义；对四 record 在当前代码库中**均无集合注入调用**（§3）。
- NewsItem 的"L5 双路径防御拷贝"实际只覆盖 ①+②，**不覆盖 ③**（`with {}` 空克隆仍共享数组引用）——但这在当前调用方下无后果：唯一来源数组是 ctor 的 ToArray 产物，且属性仅以 `IReadOnlyList` 暴露（`ImmutabilityTests.cs:21-22` 注释明确承认并守此契约："with 走拷贝构造：Dependencies 数组引用共享，但仅以 IReadOnlyList 暴露（不可写，C5）"）。

---

## 2. 评估 1：威胁模型量化

**威胁定义**（题目给定）：调用方传可变 List 后，外部 mutate 实例可变状态。

**方法**：全仓 grep `swdm2/src` 的 `new (GameInfo|WorkshopItem|CollectionDetails|NewsItem)\b`（35 处命中），逐一读上下文判定：是否传集合？构造后是否保留可变集合引用并 mutate？

### 2.1 调用点全清单与威胁判定

| # | 类型 | 位置 | 集合注入方式 | 保留外部可变引用并 mutate？ | 威胁 |
|---|---|---|---|---|---|
| 1–25 | GameInfo | `swdm2\src\Swdm2.App\ViewModels\GameAliasTable.cs:24-49`（25 行） | ctor 第 3 参=内联 `new[] { ... }` 数组字面量 | 否（每次构造新数组，无人持有） | 🟢 无 |
| 26 | GameInfo | `swdm2\src\Swdm2.Steam\Web\StoreSearchClient.cs:109-111` | 不传 aliases（默认 null→空数组） | —— | 🟢 无 |
| 27 | WorkshopItem | `swdm2\src\Swdm2.App\ViewModels\MainShellViewModel.cs:125-126` | 不传 dependencies（3 参 ctor） | —— | 🟢 无 |
| 28 | WorkshopItem | `swdm2\src\Swdm2.App\ViewModels\ModDetailPageViewModel.cs:412-415` | 不传 dependencies；init 只赋 `FileSize`（标量） | —— | 🟢 无 |
| 29 | WorkshopItem | `swdm2\src\Swdm2.Steam\Community\CommunityPageSource.cs:119` | 不传 dependencies；init 只赋 `PreviewUrl`（标量） | —— | 🟢 无 |
| 30 | WorkshopItem | `swdm2\src\Swdm2.Steam\Community\CommunityPageSource.cs:139-143` | 不传 dependencies；init 只赋 `Creator`/`PreviewUrl`（标量） | —— | 🟢 无 |
| 31 | WorkshopItem | `swdm2\src\Swdm2.Steam\Web\SteamWebApiClient.cs:253-265`（MapToWorkshopItem） | 不传 dependencies；init 只赋 5 个标量（Description/FileSize/PreviewUrl/Creator/LastUpdatedUtc） | —— | 🟢 无 |
| 32 | NewsItem | `swdm2\src\Swdm2.Steam\News\NewsClient.cs:364-372` | ctor 不传 tags；init 只赋 6 个标量（Summary/Url/Author/PublishedUtc/FeedLabel/Source） | —— | 🟢 无（**Tags 恒为空数组**） |
| 33 | NewsItem | `swdm2\src\Swdm2.Steam\News\RssFeedParser.cs:138-146` | ctor 不传 tags；init 只赋 5 个标量 | —— | 🟢 无（**Tags 恒为空数组**） |
| 34 | CollectionDetails | `swdm2\src\Swdm2.Steam\Web\SteamWebApiClient.cs:182-183` | **传 `allChildren`（真实可变 `List<PublishedFileId>`，:176 持续 `.Add`）** | 否——ctor `.ToArray()`（CollectionDetails.cs:21）**已拦截**；且构造后立即 return，allChildren 为方法局部变量，方法结束后无人持有 | 🟢 无（**防御拷贝唯一真实有效场景**） |

**补充：tests 侧 init setter 集合注入（威胁测试本身）**
- `swdm2\tests\Swdm2.UiTests\Tests\ModDetail\ModDetailPageViewModelTests.cs:63`（及 :145/:163/:169）、`swdm2\tests\Swdm2.UiTests\Tests\ModDetail\ModDetailTryLoadTests.cs:105`：`new WorkshopItem(...) { Dependencies = new[] {...} }`——**src+tests 全仓仅有的 WorkshopItem.Dependencies init setter 注入**，注入物为 `new[]` 数组字面量（构造即弃，无外部 mutate）。
- `swdm2\tests\Swdm2.Core.Tests\Domain\NewsDomainTests.cs:109`：`Tags = mutable`（可变 `List<string>`）+ :96 `mutable.Add("突变")`——**这正是验证威胁被拦截的测试**（L5 修债测试，期望"突变不污染实例"）。

### 2.2 新闻 / 价格真实路径专项判定（题目点名）

- **新闻路径**（NewsClient ISteamNews + RssFeedParser store RSS）：`Tags` 在 `swdm2/src` **零赋值**（25+10 个 src 构造点中无一处注入 Tags，两个新闻源构造器都只走 ctor 3 参 + 标量 init）。新闻路径**根本不产生集合注入**，威胁不成立。
- **价格路径**（PriceSnapshot）：`PriceSnapshot.cs` 全部字段为标量/值对象——`Money? Current`、`Money? HistoricalLow`、`PriceChange Change`（枚举）、`PriceSource Source`、`DateTimeOffset FetchedAt`、`bool IsAuthoritative`、`string? ModelName`。**无任何集合字段**，价格路径**结构性不可能**构成"可变集合 mutate"威胁。`PriceChannelRouter.cs:230/233/242` 的 with 只改 `Change` 标量；`PriceCache.cs:144` 的 `s with { }` 空克隆是纯标量克隆（`PriceCache.cs:9` 注释"字段图不可变 ⇒ with 即深拷贝"**在此类型上成立**）。

### 2.3 评估 1 结论

**威胁 = 纯理论**。35 处 src 构造点中 0 处"构造后保留可变集合引用并 mutate"；唯一真实可变集合注入（CollectionDetails，#34）被 ctor 防御拷贝**完全拦截**，且注入物是局部变量。威胁模型的两个被点名路径（新闻/价格）一个零集合注入、一个结构性无集合。

---

## 3. 评估 2：with 表达式实际调用点计数

**方法**：全仓 grep `\bwith\s*\{`（swdm2/src + swdm2/tests，*.cs），共 **35 处**（src 13 处含 2 处注释文字，tests 22 处）。

### 3.1 分类统计

| 分类 | 计数 | 说明 |
|---|---|---|
| src 侧真实 with 表达式 | **11** | 全部作用于**非** core 四 record 的类型（Segment / PriceSnapshot / CDN 句柄 / SteamCmdDeployment / SphereGameTile） |
| src 侧注释中的 "with {}" | 2 | `NewsItem.cs:5`（文档注释）、`PriceCache.cs:9`（注释） |
| tests 侧 with | **22** | 19 处标量 with + 3 处 `with { }` 空克隆（缓存出口深拷贝） |
| **src 侧对 core 四 record 的 with** | **0** | —— |
| **对 core 四 record 的 with 集合属性修改（src+tests）** | **0** | 四 record 的 with 只用于标量（Title/Source）或空克隆 |

### 3.2 src 侧 11 处真实 with 明细

| 位置 | 类型 | with 修改字段 | 涉及集合属性？ |
|---|---|---|---|
| `swdm2\src\Swdm2.App\Ui\Controls\HomeSphere\HomeSphereControl.xaml.cs:160` | SphereGameTile（App 域 record） | `AssignedTriangles = tris` | **是**（唯一一例，见下） |
| `swdm2\src\Swdm2.Downloads\Segments\SegmentPlanner.cs:59` | Segment | `End = mid`（标量） | 否 |
| `swdm2\src\Swdm2.Downloads\Segments\SegmentPlanner.cs:78` | Segment | `Done = true`（标量） | 否 |
| `swdm2\src\Swdm2.Steam\Cdn\SteamKitCdnClient.cs:122` | CDN 句柄 record | `DepotKey, CdnAuthToken` | 否（标量） |
| `swdm2\src\Swdm2.Steam\Cdn\SteamKitSessionManager.cs:83` | attempt record | `GuardCode = code`（标量） | 否 |
| `swdm2\src\Swdm2.Steam\Prices\Cache\PriceCache.cs:144` | PriceSnapshot | `with { }` 空克隆 | 否（类型无集合字段） |
| `swdm2\src\Swdm2.Steam\Prices\Router\PriceChannelRouter.cs:230` | PriceSnapshot | `Change = PriceChange.None`（标量） | 否 |
| `swdm2\src\Swdm2.Steam\Prices\Router\PriceChannelRouter.cs:233` | PriceSnapshot | `Change = InferChange(...)`（标量） | 否 |
| `swdm2\src\Swdm2.Steam\Prices\Router\PriceChannelRouter.cs:242` | PriceSnapshot | `Change = PriceChange.None`（标量） | 否 |
| `swdm2\src\Swdm2.Steam\SteamCmd\SteamCmdDeployer.cs:151` | SteamCmdDeployment | `ExePath = exe`（标量） | 否 |

**唯一 with 集合属性真实用例**：`HomeSphereControl.xaml.cs:160` `(GameTiles[t]) with { AssignedTriangles = tris }`，宿主是 `SphereGameTile`（`swdm2\src\Swdm2.App\Ui\Controls\HomeSphere\SphereGameTile.cs:9`，App 域 record，**非 core 四 record**）；注入物 `tris` 是局部 `new List<int>(perTile)`（:152），构造后进入 `_tiles`（:162）→ `RebuildTiledMesh`（:163）只读遍历，**无构造后 mutate**。该用例本身也是安全的。

### 3.3 tests 侧 22 处中与 core 四 record 相关的全部 6 处

| 位置 | 类型 | with 内容 |
|---|---|---|
| `swdm2\tests\Swdm2.Core.Tests\Domain\ImmutabilityTests.cs:16` | WorkshopItem | `with { Title = "改名" }`（标量） |
| `swdm2\tests\Swdm2.Core.Tests\Domain\NewsDomainTests.cs:81` | NewsItem | `with { Title = "改名" }`（标量） |
| `swdm2\tests\Swdm2.Core.Tests\Domain\NewsDomainTests.cs:149` | NewsItem | `with { Source = NewsSource.SteamNews }`（标量） |
| `swdm2\tests\Swdm2.Steam.Tests\Community\CommunitySourceTests.cs:162` | `IReadOnlyList<WorkshopItem>` | `list.Select(i => i with { })`（**空克隆**=AsyncCache D1.6 出口深拷贝委托） |
| `swdm2\tests\Swdm2.Steam.Tests\Community\CommunitySourceTests.cs:189` | WorkshopItem | `item with { }`（空克隆，缓存 clone 委托；注释："record ctor 参数名与属性不匹配，默认 JSON 往返克隆器报错（弯路）"） |
| `swdm2\tests\Swdm2.Steam.Tests\Community\CommunitySourceTests.cs:213` | WorkshopItem | `item with { }`（空克隆） |

**空克隆的引用共享后果分析**：`with { }` 使克隆体与原实例共享同一 `Dependencies` 数组引用（ctor ToArray 产物）。**不构成威胁**，因为：(1) 该数组是 ctor `.ToArray()` 产物，**调用方原本就拿不到**；(2) 属性仅以 `IReadOnlyList<PublishedFileId>` 暴露，无写入 API（`ImmutabilityTests.cs:35-36` 守此不变量）；(3) 唯一能写入的路径是强制 `((PublishedFileId[])item.Dependencies)[i] = ...` 强转，属恶意/错误代码，不在威胁模型内。`CommunitySourceTests.cs:200-201` 同时守"结构性相等 + 非同一实例"两个断言，缓存语义未被破坏。

### 3.4 评估 2 结论

**core 四 record 上的 with 集合修改 = 0 次；src 侧对四 record 的 with = 0 次。** copy ctor 绕过 init setter 是确实的 C# 机制事实，但**在本代码库中没有人走这条路**（"零 with 调用=绕过只是理论路径"判定成立）。四 record 唯一的 with 用法是 tests 里的标量修改与缓存空克隆。

---

## 4. 评估 3：路线②改造成本量化

路线②原始描述：集合属性改**私有 setter + 工厂方法**创建（强制所有拷贝经工厂，消灭绕过路径）。

### 4.1 ⚠️ 关键技术发现：路线②在 record 前提下**不能**消灭绕过

`with` 表达式的合成 copy constructor 对**未指定的成员**做字段级引用复制，**不经过任何 init setter，无论其可见性是 public 还是 private**。把 init setter 改私有：

- ✅ 能挡住**对象初始化器**（`new T { Prop = list }`，程序集外不可用）；
- ❌ **挡不住 `with { }` / `with { Prop = list }`**（合成 copy ctor 在**编译时可访问的属性**上工作，同程序集/可访问域内照样绕过——而四 record 与其消费方全在同一个解决方案内）。

**推论**：路线②要真正"消灭绕过路径"，必须**同时放弃 record**（改为 `sealed class` + 显式拷贝方法/工厂），否则花掉的改造成本只买来"半个防御"。这使路线②的真实成本与风险显著高于表面估计。反之，若接受"record 保留"，则路线②单独执行就只能挡对象初始化器——而那个缺口恰恰可以用便宜 10 倍的方式堵上（§6 的 ImmutableArray 方案）。

### 4.2 受影响属性清单（4 个）

| 属性 | 文件 | 当前行号 | 当前防御 | init setter 集合注入调用点 |
|---|---|---|---|---|
| `GameInfo.Aliases` | `swdm2\src\Swdm2.Core\Domain\GameInfo.cs:16` | :16（属性）+:22-28（ctor） | 仅 ctor 拷贝 | src 0 / tests 1（`ImmutabilityTests.cs:63-64` ctor 传 List=ctor 路径测试；**无 init 注入**） |
| `WorkshopItem.Dependencies` | `swdm2\src\Swdm2.Core\Domain\WorkshopItem.cs:31` | :31（属性）+:37-44（ctor） | 仅 ctor 拷贝 | src 0 / tests 5（UiTests `ModDetailPageViewModelTests.cs:63/145/163/169`、`ModDetailTryLoadTests.cs:105`） |
| `CollectionDetails.ChildIds` | `swdm2\src\Swdm2.Core\Domain\CollectionDetails.cs:15` | :15（属性）+:17-22（ctor） | 仅 ctor 拷贝 | src 0 / tests 0 |
| `NewsItem.Tags` | `swdm2\src\Swdm2.Core\Domain\NewsItem.cs:40-44` | :37-44（自定义 init 已拷贝）+:47-53（ctor） | **ctor+init 双路径**（L5 修债已完成） | src 0 / tests 2（`NewsDomainTests.cs:109`（可变 List 验证）、:128（null 降级）） |

### 4.3 调用方改造点计数（路线②执行清单）

| 改造项 | 数量 | 位置 |
|---|---|---|
| 类型定义重构（属性私有 setter + 工厂方法 + 若彻底则 record→class） | **4** | GameInfo.cs / WorkshopItem.cs / CollectionDetails.cs / NewsItem.cs |
| src 调用方改造（使用 with 或对象初始化器集合赋值的位置） | **0** | src 侧对四属性零集合注入（§2.1）、零 with（§3.1） |
| tests 调用方改造 | **7** | WorkshopItem init 注入 5 处（UiTests 5 处）+ NewsItem Tags init 注入 2 处（NewsDomainTests，**含 L5 修债测试本身需重写**） |
| 相等性成员重写 | 0（若保持 record） / 需补（若改 class） | 四 record 已**手写** `Equals` + `GetHashCode`；但 record 合成的 `==`/`!=` 运算符与 `ToString` 在改 class 后需手动补齐 |
| 现有契约文档/注释修订 | ≥2 | `NewsItem.cs:4-5`（L5 双路径表述）、`ImmutabilityTests.cs:21`（with 引用共享契约注释） |

### 4.4 评估 3 结论

路线②表面成本（4 属性 + 7 调用方，src 零改动）**看似很小**；但 §4.1 的机理发现意味着：**在 record 前提下执行路线②只能买"半个防御"**（挡对象初始化器、挡不住 with），而消灭 with 绕过必须连带 record→class 迁移（+`==`/`!=`/`ToString` 手写 + 全部 `with` 语义消失波及测试与缓存克隆委托——`CommunitySourceTests.cs:189` 的注释已记录"默认 JSON 往返克隆器报错（弯路）"，缓存克隆路径对工厂方法的重选敏感）。

---

## 5. 两路线对比表

| 维度 | 路线①：record 原生 with 语义 | 路线②：私有 setter + 工厂方法 |
|---|---|---|
| **核心主张** | 承认 copy ctor 绕过 init setter 的事实，以 with 为合法主拷贝路径；防御重点放在"集合本身不可变"与"ctor 拷贝" | 强制所有构造/拷贝经工厂，从语法上消灭绕过 |
| **能否消灭"with 绕过"** | 不消灭（承认它），但用"集合以 IReadOnlyList 暴露 + 唯一来源是 ToArray 产物"把后果降为零 | **record 前提下不能**（§4.1）；要彻底须放弃 record |
| **对现存真实缺口（GameInfo/WorkshopItem/CollectionDetails 的 auto-init 不拷贝）** | 需配套：要么三类型补自定义 init 拷贝（同 NewsItem 的 L5 模式，已有现成模板），要么改不可变集合类型 | 私有 setter 可挡（但同程序集内可绕） |
| **真实威胁覆盖（§2 判定=0 处）** | 足够（威胁本来就是纯理论） | 足够（同样足够，过剩） |
| **代码改动量** | 0–3 个文件（可选加固）；src 调用方 0 改动 | 4 类型重构 + 7 测试改造；若彻底=record→class 迁移 + 相等性运算符手写 + 缓存克隆委托重选 |
| **回归风险** | 低（不动调用方；with 拷贝语义在 tests 已被断言锁定） | 中高（缓存克隆委托路线敏感：`CommunitySourceTests.cs:189` 注释已记录默认克隆器报错弯路；7 个测试需重写） |
| **与 C5 缓存语义一致性** | `with {}` 空克隆=缓存出口深拷贝现状（CommunitySourceTests 三处依赖），无冲突 | 缓存 clone 委托需从 `with {}` 迁移到工厂方法，否则失效 |
| **与 L5 修债契约（NewsItem 双路径）一致性** | 一致（L5 模式即路线①的应用：承认 init/with 都是合法注入路径并都拷贝） | 需重写 NewsItem 的 L5 表述与其 2 个修债测试（`NewsItem.cs:4-5`、`NewsDomainTests.cs:103-131`） |
| **可维护性** | 高（record 标准语义，C# 惯例；契约注释 `ImmutabilityTests.cs:21` 已守） | 中（工厂方法=自创惯例，偏离 record 原生语义，后续新类型须记住走工厂——正是想避免的"靠记忆"债务） |
| **成本 / 收益比** | **低成本，收益=覆盖全部真实情景** | 高成本，收益=消灭一个 0 调用方的理论路径（且 record 下只能消灭一半） |

---

## 6. 推荐路线（附理由；最终裁决归 core-lead / captain）

### 推荐：**路线①**（保持 record + with 语义）

**理由（按证据强度排序）**：

1. **威胁评估为 0**（§2）：35 处 src 构造调用点全数判定，无一处"构造后保留可变集合引用并 mutate"；题目点名的新闻路径 Tags 零注入、价格路径 PriceSnapshot 结构性无集合字段。防御拷贝当前抵御的是不存在的攻击。
2. **绕过路径零调用**（§3）：core 四 record 的 with 集合修改=0 次，src 对四 record 的 with=0 次。"零 with 调用=绕过只是理论路径"的判据成立。
3. **路线②在 record 前提下只能买半个防御**（§4.1）：私有 init 挡不住合成 copy ctor，要彻底须 record→class——成本/风险跃升，而收益仍是"消灭 0 调用方的理论路径"。
4. **路线①已有成功先例且零成本**：NewsItem 的 L5 修债（`NewsItem.cs:37-44` 自定义 init 拷贝 + `NewsDomainTests.cs:103-131` 三测）就是路线①的应用，已交付、已测试、已锁定。
5. **缓存语义依赖 with**：AsyncCache 的 D1.6 出口深拷贝委托 `i with { }`（CommunitySourceTests 三处）是 C5 缓存契约的承重结构，路线②要求迁移它，回归风险不对称。

### 若 core-lead 仍想加固（可选，低成本，排序建议）

- **加固 A（推荐，零调用方改动）**：四属性的集合类型从 `IReadOnlyList<T>` 存 `T[]` 改为 `ImmutableArray<T>`（或 .NET 8 `FrozenSet`）——**在类型层让集合不可变**，则 with 空克隆的引用共享彻底无害（连"强转写入"都不可能）。改动=4 个 Domain 文件内部 + ctor/init 的 `.ToImmutableArray()`；调用方 0 改动（IReadOnlyList 向下兼容读取；`ImmutabilityTests.cs:35-36` 的 `IsAssignableFrom<IReadOnlyList<T>>` 断言仍过）。这把"防御靠约定"升级为"防御靠类型"，成本远低于路线②。
- **加固 B（若维持现状）**：为 GameInfo/WorkshopItem/CollectionDetails 补 NewsItem 式自定义 init 拷贝（堵 §1 表格中的路径②真实缺口），模板现成（`NewsItem.cs:40-44`）。src 调用方 0 改动（无人经此路径注入集合）。
- **加固 C（文档级）**：在 `ImmutabilityTests.cs:21` 契约注释基础上，把"集合字段唯一合法来源=ctor/ ToArray 产物"写入域契约文档，防未来新增构造路径遗忘。

### 明确不做（本波）

- 不落任何产品代码（captain 裁定：本波只评估）。
- 不推荐路线② standalone（record 前提下性价比最差：挡不住 with 却花掉 4 类型 + 7 测试 + 缓存委托迁移的改造）。
- 不推荐 record→class 全迁移（为 0 威胁付出相等性运算符手写 + 全部 with 语义丢失的代价，且波及 App/Steam/Downloads 域的 with 调用方——§3.2 的 11 处 src with 中至少 PriceSnapshot/Segment 的拷贝模式会被牵连）。

---

## 7. 原始数据附录

### 7.1 grep 计数汇总

| grep | 范围 | 模式 | 命中 |
|---|---|---|---|
| 构造调用点 | swdm2/src | `new (GameInfo|WorkshopItem|CollectionDetails|NewsItem)\b` | 35 |
| with 表达式 | swdm2/src + swdm2/tests | `\bwith\s*\{` | 35（src 13 含 2 注释 / tests 22） |
| 集合属性赋值 | swdm2/src + swdm2/tests | `\b(Aliases|Dependencies|ChildIds|Tags)\s*=` | 20（src 7 含定义文件 5 + VM 层 2 / tests 13，其中 core 四属性的 init 注入=7） |

### 7.2 完整文件清单（file:line）

**构造调用点（35，全部见 §2.1 表格）**：GameAliasTable.cs:24-49 ×25；StoreSearchClient.cs:109；MainShellViewModel.cs:125；ModDetailPageViewModel.cs:412；CommunityPageSource.cs:119、139；SteamWebApiClient.cs:183、253；NewsClient.cs:364；RssFeedParser.cs:138。

**with 表达式（35）**：
- src 11 真实 + 2 注释：见 §3.2 表格。
- tests 22：`ImmutabilityTests.cs:16/81/96`；`NewsDomainTests.cs:48/81/149`；`PricingTests.cs:19/74/84/110/141/158`；`StrongIdsTests.cs:70/71`；`EventBusTests.cs:161`；`Dl1HardKillAndChecksumTests.cs:143/200`；`HttpSegmentKestrelTests.cs:175`；`SteamKitCdnClientChunkTests.cs:158`；`CommunitySourceTests.cs:162/189/213`；`WorkshopBrowseItemActionsTests.cs:50`。

**core 四属性 init setter 集合注入（7）**：`ModDetailPageViewModelTests.cs:63/145/163/169`；`ModDetailTryLoadTests.cs:105`；`NewsDomainTests.cs:109/128`。

**非 core 宿主的同名属性赋值（排除项，易误判）**：`ModDetailPageViewModel.cs:193` `Dependencies = new List<string>`（**VM 属性**，`List<string>` 类型，与 core `IReadOnlyList<PublishedFileId>` 无关）；`WorkshopBrowseItem.cs:48/88` `Tags:`（主 ctor 参数，非 init setter）；`AsyncCacheTests.cs:31/174` `Tags = [...]`（测试辅助类型 MutableListHolder 的可变 Tags，用于验证缓存深拷贝，非 core 类型）。

### 7.3 评估方法

- 环境：Windows，bash 工具实跑 PowerShell 5.1；搜索用 `Get-ChildItem -Recurse -Filter *.cs | Select-String -Pattern`（glob/grep 工具在本机 IO 忙时 30s 超时，PS 管道为指引推荐路径）。
- 全部计数与 file:line 均为工具实测输出；调用点威胁判定逐条读取了源码上下文（见 §2.1 引用的行号区间）。
- 未做任何 src/tests 文件修改；未 git commit。
