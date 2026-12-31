# IncreasingFund

一个聚焦“全球大盘表现”的轻量投资看板。页面展示 A 股、港股、美股及亚太/欧洲代表市场的最近收盘、日涨跌、区间收益、历史走势和对应 ETF 参考买点。

## 技术结构

- `IncreasingFund.Business`：.NET 8/C# 多数据源行情抓取、Fallback、交易时段过滤、收益及分位买点计算。
- `IncreasingFund.Business.Test`：零第三方依赖的计算测试。
- `site`：GitHub Pages 静态页面，无前端框架或外部脚本依赖。
- `.github/workflows/pages.yml`：工作日北京时间 17:30、21:30 更新数据并部署 Pages。

行情按“腾讯行情 → 东方财富 → 上次成功快照”降级，是定时更新的日线收盘快照，不是实时行情。每个外部数据源由独立 C# 类负责请求和解析；Actions 会把成功数据提交回仓库供下次 Fallback。参考买点按近五年指数价格分位与当前 ETF 价格等比例折算，不构成投资建议。

## 本地验证

```powershell
dotnet build IncreasingFund.sln --configuration Release
dotnet run --project IncreasingFund.Business.Test/IncreasingFund.Business.Test.csproj --configuration Release --no-build
dotnet run --project IncreasingFund.Business/IncreasingFund.Business.csproj --configuration Release --no-build -- site/data.js
```

直接用任意静态 HTTP 服务器打开 `site` 目录即可预览页面。
