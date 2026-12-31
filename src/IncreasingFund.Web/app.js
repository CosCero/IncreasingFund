(() => {
	"use strict";

	const data = window.MARKET_DATA;
	const root = document.documentElement;
	const toggle = document.getElementById("themeToggle");
	function showTheme() {
		toggle.textContent = root.dataset.theme === "dark" ? "切换浅色" : "切换深色";
	}
	toggle.addEventListener("click", () => {
		root.dataset.theme = root.dataset.theme === "dark" ? "light" : "dark";
		showTheme();
		try { localStorage.setItem("theme", root.dataset.theme); }
		catch (error) { console.warn("无法保存主题偏好", error); }
	});
	showTheme();
	function navigate() {
		const portfolio = location.hash === "#portfolio";
		document.getElementById("markets").hidden = portfolio;
		document.getElementById("portfolio").hidden = !portfolio;
		document.querySelectorAll(".tabs a").forEach(link => {
			if (link.hash === (portfolio ? "#portfolio" : "#markets")) {
				link.setAttribute("aria-current", "page");
				document.title = `Increasing Fund · ${link.textContent}`;
			} else link.removeAttribute("aria-current");
		});
		document.getElementById("updatedAt").textContent = portfolio
			? (window.PORTFOLIO_DATA?.length ? `共同收盘 ${window.PORTFOLIO_DATA.at(-1).date}` : "组合数据不可用")
			: data?.markets?.length ? `更新于 ${new Date(data.updatedAt).toLocaleString("zh-CN", { hour12: false })}` : "暂无可用数据";
		document.getElementById("source").textContent = portfolio
			? "数据来源：东方财富 · 中证指数" : `数据来源：${data?.source || "—"}`;
		window.scrollTo(0, 0);
	}
	window.addEventListener("hashchange", navigate);
	navigate();
	if (!data?.markets?.length) {
		return;
	}

	const groups = ["A股", "港股", "美股", "亚太与欧洲"];
	const groupLabels = {
		"A股": "红涨绿跌 · Mainland China",
		"港股": "绿涨红跌 · Hong Kong",
		"美股": "绿涨红跌 · United States",
		"亚太与欧洲": "沪深场内 ETF · 红涨绿跌"
	};
	const dialog = document.getElementById("marketDialog");
	let selectedMarket = null;
	let selectedRange = 252;

	const formatNumber = value => new Intl.NumberFormat("zh-CN", { maximumFractionDigits: value < 10 ? 3 : 2 }).format(value);
	const formatPercent = value => value == null ? "—" : `${value >= 0 ? "+" : ""}${value.toFixed(2)}%`;
	const trendClass = (value, market) => {
		const usesMainlandColors = market === "cn";
		const useRed = value >= 0 ? usesMainlandColors : !usesMainlandColors;
		return useRed ? "trend-red" : "trend-green";
	};

	const trendColor = (isGain, market) => {
		const usesMainlandColors = market === "cn";
		return isGain === usesMainlandColors ? "var(--red)" : "var(--green)";
	};

	function svgElement(name, attributes = {}) {
		const element = document.createElementNS("http://www.w3.org/2000/svg", name);
		Object.entries(attributes).forEach(([key, value]) => element.setAttribute(key, value));
		return element;
	}

	function linePath(series, width, height, padding = 3) {
		if (series.length < 2) return "";
		const values = series.map(point => Number(point.close));
		const min = Math.min(...values);
		const max = Math.max(...values);
		const spread = max - min || 1;
		return series.map((point, index) => {
			const x = padding + index / (series.length - 1) * (width - padding * 2);
			const y = padding + (max - Number(point.close)) / spread * (height - padding * 2);
			return `${index === 0 ? "M" : "L"}${x.toFixed(1)},${y.toFixed(1)}`;
		}).join(" ");
	}

	function createSparkline(market) {
		const svg = svgElement("svg", { viewBox: "0 0 240 40", class: "sparkline", "aria-hidden": "true" });
		const points = market.series.slice(-60);
		svg.append(svgElement("path", {
			d: linePath(points, 240, 40),
			fill: "none",
			stroke: trendColor(market.changePercent >= 0, market.market),
			"stroke-width": "2",
			"stroke-linecap": "round",
			"stroke-linejoin": "round"
		}));
		return svg;
	}

	function createCard(market) {
		const card = document.createElement("button");
		card.type = "button";
		card.className = "market-card";
		card.setAttribute("aria-label", `查看${market.name}详情`);

		const top = document.createElement("div");
		top.className = "card-top";
		const title = document.createElement("div");
		const heading = document.createElement("h3");
		heading.textContent = market.name;
		const symbol = document.createElement("span");
		symbol.className = "symbol";
		symbol.textContent = market.symbol;
		title.append(heading, symbol);
		const region = document.createElement("span");
		region.className = "region-pill";
		region.textContent = market.region;
		top.append(title, region);

		const priceRow = document.createElement("div");
		priceRow.className = "card-price-row";
		const price = document.createElement("strong");
		price.className = "price";
		price.textContent = formatNumber(market.price);
		const change = document.createElement("span");
		change.className = `change ${trendClass(market.changePercent, market.market)}`;
		change.textContent = formatPercent(market.changePercent);
		priceRow.append(price, change);

		const footer = document.createElement("div");
		footer.className = "card-footer";
		const date = document.createElement("span");
		date.textContent = `${market.date} · ${market.dataSource || "历史快照"}`;
		date.title = market.dataSource || "历史快照";
		const hint = document.createElement("span");
		hint.textContent = "查看详情 ↗";
		footer.append(date, hint);
		card.append(top, priceRow, createSparkline(market), footer);
		card.addEventListener("click", () => openDialog(market));
		return card;
	}

	function renderGroups() {
		const container = document.getElementById("marketGroups");
		groups.forEach(groupName => {
			const markets = data.markets.filter(market => market.region === groupName);
			if (!markets.length) return;
			const section = document.createElement("section");
			section.className = "market-group";
			const heading = document.createElement("div");
			heading.className = "group-heading";
			const title = document.createElement("h2");
			title.textContent = groupName;
			const label = document.createElement("span");
			label.textContent = groupLabels[groupName];
			heading.append(title, label);
			const grid = document.createElement("div");
			grid.className = "card-grid";
			markets.forEach(market => grid.append(createCard(market)));
			section.append(heading, grid);
			container.append(section);
		});
	}

	function renderChart() {
		const host = document.getElementById("chart");
		host.replaceChildren();
		const series = selectedMarket.series.slice(-selectedRange);
		const svg = svgElement("svg", { viewBox: "0 0 840 270", preserveAspectRatio: "none" });
		const isPositive = series.at(-1).close >= series[0].close;
		const color = trendColor(isPositive, selectedMarket.market);
		[0, 1, 2, 3].forEach(row => svg.append(svgElement("line", {
			x1: "0", y1: String(20 + row * 70), x2: "840", y2: String(20 + row * 70),
			stroke: "var(--line)", "stroke-width": "1"
		})));
		svg.append(svgElement("path", {
			d: linePath(series, 840, 250, 10), fill: "none", stroke: color,
			"stroke-width": "3", "stroke-linecap": "round", "stroke-linejoin": "round"
		}));
		host.append(svg);
	}

	function appendMetric(host, label, value, market) {
		const wrapper = document.createElement("div");
		const term = document.createElement("dt");
		term.textContent = label;
		const definition = document.createElement("dd");
		definition.textContent = formatPercent(value);
		if (value != null) definition.className = trendClass(value, market);
		wrapper.append(term, definition);
		host.append(wrapper);
	}

	function openDialog(market) {
		selectedMarket = market;
		selectedRange = 252;
		document.getElementById("dialogSymbol").textContent = `${market.region} · ${market.symbol}`;
		document.getElementById("dialogTitle").textContent = market.name;
		document.getElementById("dialogMeta").textContent = `${formatNumber(market.price)} · ${formatPercent(market.changePercent)} · ${market.date} · ${market.dataSource || "历史快照"}`;
		document.querySelectorAll("[data-range]").forEach(button => button.classList.toggle("active", button.dataset.range === "252"));
		const metrics = document.getElementById("returnMetrics");
		metrics.replaceChildren();
		appendMetric(metrics, "当日", market.changePercent, market.market);
		appendMetric(metrics, "近1月", market.monthReturn, market.market);
		appendMetric(metrics, "近6月", market.sixMonthReturn, market.market);
		appendMetric(metrics, "近1年", market.yearReturn, market.market);
		document.getElementById("etfMeta").textContent = `${market.etfName} · ${market.etfCode} · 当前 ${formatNumber(market.etfPrice)}`;
		const tiers = document.getElementById("buyTiers");
		tiers.replaceChildren();
		market.buyTiers.forEach(tier => {
			const card = document.createElement("div");
			card.className = "buy-tier";
			const label = document.createElement("span");
			label.textContent = tier.label;
			const price = document.createElement("strong");
			price.textContent = `¥${formatNumber(tier.etfPrice)}`;
			const detail = document.createElement("small");
			detail.textContent = `指数 ${formatNumber(tier.indexLevel)} · 距当前 ${formatPercent(tier.distancePercent)}`;
			card.append(label, price, detail);
			tiers.append(card);
		});
		renderChart();
		dialog.showModal();
	}

	document.getElementById("dialogClose").addEventListener("click", () => dialog.close());
	dialog.addEventListener("click", event => {
		if (event.target === dialog) dialog.close();
	});
	document.getElementById("rangeControls").addEventListener("click", event => {
		const button = event.target.closest("button[data-range]");
		if (!button || !selectedMarket) return;
		selectedRange = Number(button.dataset.range);
		document.querySelectorAll("[data-range]").forEach(item => item.classList.toggle("active", item === button));
		renderChart();
	});

	const advancers = data.markets.filter(market => market.changePercent >= 0);
	const leader = [...data.markets].sort((left, right) => right.changePercent - left.changePercent)[0];
	document.getElementById("advancers").textContent = String(advancers.length);
	document.getElementById("decliners").textContent = String(data.markets.length - advancers.length);
	document.getElementById("leader").textContent = leader.name;
	renderGroups();
})();
