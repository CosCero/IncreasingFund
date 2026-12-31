# IncreasingFund

轻量投资看板，支持浅色与深色主题。全球大盘页展示 A 股、港股、美股及亚太/欧洲代表市场的最近收盘、日涨跌、区间收益、历史走势和对应 ETF 参考买点。

## 永久投资组合

场内页 `#portfolio-exchange` 的独立快照 `portfolio-exchange.js` 使用以下人民币序列的共同交易日，从 2013-07-29 开始，不受大盘五年窗口限制：

| 配置 | 数据源与口径 |
| --- | --- |
| 股票 25% | 纳斯达克 100 15%（东方财富 513100 ETF 后复权）+ 红利低波 10%（中证全收益 H20269；关闭再投资改用价格指数 H30269，不累计现金股息） |
| 黄金 25% | 东方财富 518880 场内 ETF 后复权收盘价 |
| 债券 25% | 中证 30 年期国债指数 931080 |
| 现金 25% | [银华日利 511880](https://www.yhfund.com.cn/main/fund/funddetail/index.shtml?product_code=511880)，东方财富场内货币基金后复权收盘价，代表现金等价物而非零息现金 |

场外页 `#portfolio-otc` 的独立快照 `portfolio-otc.js` 从 2019-07-15 开始，使用天天基金披露的人民币净值。各页的“页面更新于”表示该页快照最后成功生成的北京时间，回退时保留原时间。“回测数据截至”是所有标的都有数据的最后日期，不随已选区间变化。

点击股票、黄金、债券或现金卡片，可在已选回测区间内查看走势和收益。股票默认展示合计，可切换纳斯达克 100 和红利低波。近 1 月、6 月、1 年分别按 22、126、252 个交易日计算收益，需额外一个起始收盘价，样本不足时禁用对应视图。

| 配置 | 场外基金 |
| --- | --- |
| 股票 25% | 国泰纳斯达克 100（160213）15% + 华泰柏瑞中证红利低波 ETF 联接 A（007466）10% |
| 黄金 25% | 国泰黄金 ETF 联接 A（000218） |
| 债券 25% | 南方中债 7–10 年国开行债券指数 A（006961），与场内 30 年国债期限、发行人不同 |
| 现金 25% | 天弘余额宝货币（000198） |

场外非货币基金按累计净值与单位净值差额的增量计算每份分红，按当日单位净值复投；关闭红利低波再投资时仅该基金改用单位净值，不计现金股息。货币基金先按每笔万份收益复投，再对齐日期。场外按净值日期模拟，不考虑披露延迟、申赎限制和到账时间。

两个组合均首日建仓。默认每年最后一个共同交易日再平衡；也可选择任一大类占比 ≤15% 或 ≥35% 时再平衡，此时跨年不额外调仓。股票合并判断，每次调仓恢复四类各 25%，股票内部恢复纳指 15% 和红利低波 10%。年度收益独立于调仓周期，股票收益按实际持仓分段连乘。

场内、场外页按所选区间、再平衡规则和分红设置，以 10,000 元建仓。组合走势可切换净值、资产对比、持仓占比和资产金额；后两项按实际持仓展示，调仓日图例显示操作前数值。点击图上调仓点或“调仓回顾”时间轴可对照操作前后金额、占比与股票内部明细，也可每 3 秒播放一个节点，或展开完整记录。非调仓日结束的区间只显示期末估值，不额外调仓。

场内收盘价含溢折价，指数发布前为回溯数据。仅在共同交易日估值和判断调仓。年化收益用实际日数和 365.2425 天折算，波动率为共同交易日收益样本标准差乘 √252。未计交易税费、滑点。参考 [永久组合日频回测研究](https://github.com/Miaomao27/permanent-portfolio-backtest) 的多资产日频分析思路，债券使用指数而非固定利率。数据源请求失败时保留上次成功快照，日期以页面实际显示为准。

## 技术结构

- `src/IncreasingFund.Domain`：行情、买点和看板的纯领域模型（类库）。
- `src/IncreasingFund.Application`：收益计算、买点计算及多数据源 Fallback 编排（类库）。
- `src/IncreasingFund.Infrastructure`：腾讯/东方财富接口、交易日过滤及快照持久化（类库）。
- `src/IncreasingFund.Updater`：抓取数据并生成静态页面数据的命令行入口（可执行项目）。
- `src/IncreasingFund.Tests`：使用 MSTest 的标准单元测试项目。
- `src/IncreasingFund.Web`：GitHub Pages 静态页面，无前端框架或外部脚本依赖。
- `.github/workflows/pages.yml`：工作日北京时间 17:30、21:30 更新数据并部署 Pages。部署时按文件内容自动为脚本和样式链接添加缓存版本号。

项目采用统一的 .NET 仓库结构：solution、公共构建配置、C# 项目和静态站点均位于 `src`，通过 `Directory.Build.props` 统一目标框架、Nullable、Implicit Usings、警告策略以及 `artifacts` 构建输出。只有需要直接启动的 Updater 设置 `OutputType=Exe`。

行情按“腾讯行情 → 东方财富 → 上次成功快照”降级，是定时更新的日线收盘快照，不是实时行情。每个外部数据源由独立 C# 类负责请求和解析；Actions 会把成功数据提交回仓库供下次 Fallback。参考买点按近五年指数价格分位与当前 ETF 价格等比例折算，不构成投资建议。

## 本地验证

```powershell
dotnet build src/IncreasingFund.sln --configuration Release
dotnet test src/IncreasingFund.Tests/IncreasingFund.Tests.csproj --configuration Release --no-build
dotnet run --project src/IncreasingFund.Updater/IncreasingFund.Updater.csproj --configuration Release --no-build -- src/IncreasingFund.Web/data.js
dotnet run --project src/IncreasingFund.Updater/IncreasingFund.Updater.csproj --configuration Release --no-build -- --portfolio-exchange src/IncreasingFund.Web/portfolio-exchange.js
dotnet run --project src/IncreasingFund.Updater/IncreasingFund.Updater.csproj --configuration Release --no-build -- --portfolio-otc src/IncreasingFund.Web/portfolio-otc.js
```

直接用任意静态 HTTP 服务器打开 `src/IncreasingFund.Web` 目录即可预览页面。所有项目的 `bin/obj` 均统一输出到根目录的 `artifacts`：`bin` 按 Debug/Release 汇总，`obj` 按项目隔离，不会散落在源码目录中。

## 本地行情实验室

本地实验室用于输入任意指数代码、分别测试腾讯/东方财富/中证官网，并对比两条历史序列。它不修改正式市场白名单和 `data.js`，也不会被 GitHub Pages 工作流发布。

```powershell
dotnet run --project src/IncreasingFund.LocalLab/IncreasingFund.LocalLab.csproj
```

浏览器打开 `http://127.0.0.1:5188`。普通沪深指数代码会自动转换为各数据源格式；H 开头的中证指数还会自动启用中证官网探针。高级选项允许为每个数据源手动覆盖代码，以便调查特殊品种。

运行 `dotnet run --project src\IncreasingFund.LocalLab -- --rotation` 在终端对比场内年度再平衡组合与 10% 红利仓轮动组合，并生成可直接打开的 `artifacts\rotation.html`。它内嵌正式看板的页面、样式、脚本和数据，仅替换场内的 10% 仓位序列，不修改正式快照或参与发布。

按[轮动监测规则](https://github.com/endongxu555-beep/index-rotation-monitor)，历史起点持有红利低波，创业板指（399006）与红利低波（H30269）收盘点位之比低于 0.19 时转入创业板，高于 0.34 时转回，其余保持。下一共同交易日收盘按该仓当时市值换仓，仅在所选再平衡规则触发时恢复目标权重。创业板使用 ETF（159915）后复权价，红利低波使用 H20269（关闭再投资时为 H30269）。缩短回测区间时，起点沿用当日历史信号对应的持仓。
