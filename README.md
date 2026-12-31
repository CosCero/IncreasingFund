# IncreasingFund

一个聚焦“全球大盘表现”的轻量投资看板。页面展示 A 股、港股、美股及亚太/欧洲代表市场的最近收盘、日涨跌、区间收益、历史走势和对应 ETF 参考买点。

## 技术结构

- `src/IncreasingFund.Domain`：行情、买点和看板的纯领域模型（类库）。
- `src/IncreasingFund.Application`：收益计算、买点计算及多数据源 Fallback 编排（类库）。
- `src/IncreasingFund.Infrastructure`：腾讯/东方财富接口、交易日过滤及快照持久化（类库）。
- `src/IncreasingFund.Updater`：抓取数据并生成静态页面数据的命令行入口（可执行项目）。
- `src/IncreasingFund.Tests`：使用 MSTest 的标准单元测试项目。
- `src/IncreasingFund.Web`：GitHub Pages 静态页面，无前端框架或外部脚本依赖。
- `.github/workflows/pages.yml`：工作日北京时间 17:30、21:30 更新数据并部署 Pages。

项目采用统一的 .NET 仓库结构：solution、公共构建配置、C# 项目和静态站点均位于 `src`，通过 `Directory.Build.props` 统一目标框架、Nullable、Implicit Usings、警告策略以及 `artifacts` 构建输出。只有需要直接启动的 Updater 设置 `OutputType=Exe`。

行情按“腾讯行情 → 东方财富 → 上次成功快照”降级，是定时更新的日线收盘快照，不是实时行情。每个外部数据源由独立 C# 类负责请求和解析；Actions 会把成功数据提交回仓库供下次 Fallback。参考买点按近五年指数价格分位与当前 ETF 价格等比例折算，不构成投资建议。

## 本地验证

```powershell
dotnet build src/IncreasingFund.sln --configuration Release
dotnet test src/IncreasingFund.Tests/IncreasingFund.Tests.csproj --configuration Release --no-build
dotnet run --project src/IncreasingFund.Updater/IncreasingFund.Updater.csproj --configuration Release --no-build -- src/IncreasingFund.Web/data.js
```

直接用任意静态 HTTP 服务器打开 `src/IncreasingFund.Web` 目录即可预览页面。所有项目的 `bin/obj` 均统一输出到根目录的 `artifacts`：`bin` 按 Debug/Release 汇总，`obj` 按项目隔离，不会散落在源码目录中。

## 本地行情实验室

本地实验室用于输入任意指数代码、分别测试腾讯/东方财富/中证官网，并对比两条历史序列。它不修改正式市场白名单和 `data.js`，也不会被 GitHub Pages 工作流发布。

```powershell
dotnet run --project src/IncreasingFund.LocalLab/IncreasingFund.LocalLab.csproj
```

浏览器打开 `http://127.0.0.1:5188`。普通沪深指数代码会自动转换为各数据源格式；H 开头的中证指数还会自动启用中证官网探针。高级选项允许为每个数据源手动覆盖代码，以便调查特殊品种。
