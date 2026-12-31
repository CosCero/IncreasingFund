(() => {
	"use strict";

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
	const clock = new Intl.DateTimeFormat("zh-CN", {
		timeZone: "Asia/Shanghai", year: "numeric", month: "2-digit", day: "2-digit",
		hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23"
	});
	const dialog = document.getElementById("marketDialog");
	const choices = document.getElementById("assetChoices");
	const ranges = document.querySelectorAll("#rangeControls button");
	const pending = new Map();
	function loadSnapshot(key) {
		if (!pending.has(key)) {
			const script = document.createElement("script");
			script.src = snapshots[key];
			pending.set(key, new Promise((resolve, reject) => {
				script.onload = () => window[key] ? resolve() : reject(new Error(`无效快照：${script.src}`));
				script.onerror = () => reject(new Error(`无法加载快照：${script.src}`));
				document.head.append(script);
			}).finally(() => {
				pending.delete(key);
				script.remove();
			}));
		}
		return pending.get(key);
	}
	let navigation = 0;
	async function navigate() {
		const current = ++navigation;
		if (dialog.open) dialog.close();
		const key = snapshotKey();
		const otc = key === "PORTFOLIO_OTC_DATA";
		const portfolio = key !== "MARKET_DATA";
		const updatedAt = document.getElementById("updatedAt");
		const cutoffLabel = document.getElementById("cutoff");
		const source = document.getElementById("source");
		document.getElementById("markets").hidden = portfolio;
		document.getElementById("portfolio").hidden = !portfolio || !window[key];
		window.scrollTo(0, 0);
		document.querySelectorAll(".tabs a").forEach(link => {
			if (link.hash === (portfolio ? location.hash : "#markets")) {
				link.setAttribute("aria-current", "page");
				document.title = `Increasing Fund · ${link.textContent}`;
				if (portfolio) document.getElementById("portfolioTitle").textContent = link.textContent;
			} else link.removeAttribute("aria-current");
		});
		if (!window[key]) {
			updatedAt.textContent = "正在读取数据…";
			source.textContent = cutoffLabel.textContent = "";
			try {
				await loadSnapshot(key);
			} catch (error) {
				console.error(error);
				if (current === navigation) updatedAt.textContent = "快照加载失败，请刷新重试。";
				return;
			}
			if (current !== navigation) return;
			document.getElementById("portfolio").hidden = !portfolio;
		}
		const data = window.MARKET_DATA;
		if (!portfolio && !document.querySelector(".market-card")) renderMarkets(data);
		const cutoff = portfolio && window.showPortfolio(otc, openAssetDialog);
		cutoffLabel.textContent = cutoff ? `回测数据截至 ${cutoff}` : "";
		const updated = portfolio
			? (otc ? window.PORTFOLIO_OTC_UPDATED_AT : window.PORTFOLIO_EXCHANGE_UPDATED_AT)
			: data?.updatedAt;
		updatedAt.textContent = updated && Number.isFinite(Date.parse(updated))
			? `页面更新于 ${clock.format(new Date(updated))}` : "暂无更新时间";
		source.textContent = portfolio
			? "" : `数据来源：${data?.source || "—"}`;
	}

	const groupLabels = {
		"A股": "红涨绿跌 · Mainland China",
		"港股": "绿涨红跌 · Hong Kong",
		"美股": "绿涨红跌 · United States",
		"亚太与欧洲": "沪深场内 ETF · 红涨绿跌"
	};
	let selectedMarket = null;
	let selectedRange = 252;

	const priceFormat = new Intl.NumberFormat("zh-CN", { maximumFractionDigits: 2 });
	const preciseFormat = new Intl.NumberFormat("zh-CN", { maximumFractionDigits: 3 });
	const formatNumber = value => (value < 10 ? preciseFormat : priceFormat).format(value);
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

	function renderMarkets(data) {
		const container = document.getElementById("marketGroups");
		if (!data?.markets?.length) {
			container.textContent = "行情数据不可用，请检查数据快照。";
			return;
		}
		const leader = data.markets.reduce((best, market) => market.changePercent > best.changePercent ? market : best);
		document.getElementById("advancers").textContent = data.markets.filter(market => market.changePercent > 0).length;
		document.getElementById("decliners").textContent = data.markets.filter(market => market.changePercent < 0).length;
		document.getElementById("leader").textContent = leader.name;
		Object.entries(groupLabels).forEach(([groupName, groupLabel]) => {
			const markets = data.markets.filter(market => market.region === groupName);
			if (!markets.length) return;
			const section = document.createElement("section");
			section.className = "market-group";
			const heading = document.createElement("div");
			heading.className = "group-heading";
			const title = document.createElement("h2");
			title.textContent = groupName;
			const label = document.createElement("span");
			label.textContent = groupLabel;
			heading.append(title, label);
			const grid = document.createElement("div");
			grid.className = "card-grid";
			markets.forEach(market => grid.append(createCard(market)));
			section.append(heading, grid);
			container.append(section);
		});
	}

	function assetSummary(series) {
		const first = selectedRange ? series.at(-(selectedRange + 1)) : series[0];
		const last = series.at(-1);
		const ratio = last.close / first.close;
		return `${first.date} → ${last.date} · 区间收益 ${formatPercent((ratio - 1) * 100)} · 期末净值 ${ratio.toFixed(3)}（起点 1）`;
	}

	// Stack the alternatives in one grid cell so switching never changes the header height.
	function assetText(id, format) {
		document.getElementById(id).replaceChildren(...selectedMarket.items.map(item => {
			const text = document.createElement("span");
			text.textContent = format(item);
			if (item !== selectedMarket.item) text.style.visibility = "hidden";
			return text;
		}));
	}

	function renderChart() {
		const host = document.getElementById("chart");
		host.replaceChildren();
		const series = selectedRange ? selectedMarket.series.slice(-(selectedRange + 1)) : selectedMarket.series;
		if (selectedMarket.asset) {
			const last = series.at(-1);
			assetText("dialogMeta", item => assetSummary(item.series));
			const metrics = document.getElementById("returnMetrics");
			metrics.replaceChildren();
			for (const [label, days] of [["近1月", 22], ["近6月", 126], ["近1年", 252], ["回测区间", 0]]) {
				const base = days ? selectedMarket.series.at(-(days + 1)) : selectedMarket.series[0];
				appendMetric(metrics, label, base ? (last.close / base.close - 1) * 100 : null, "cn");
			}
		}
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

	function setRange(range) {
		selectedRange = range;
		for (const button of ranges) {
			const count = Number(button.dataset.range);
			button.hidden = !selectedMarket.asset && count === 0 && selectedMarket.series.length > 22;
			if (!count) button.textContent = selectedMarket.asset ? "回测区间" : "全部";
			const required = !selectedMarket.asset && count === 1250 ? count : count + 1;
			button.disabled = required > selectedMarket.series.length;
			button.classList.toggle("active", count === range);
			button.setAttribute("aria-pressed", String(count === range));
		}
		renderChart();
	}

	function openAssetDialog(items) {
		dialog.querySelector(".buy-panel").hidden = true;
		choices.hidden = items.length === 1;
		choices.replaceChildren(...items.map(item => {
			const button = document.createElement("button");
			button.type = "button";
			button.textContent = item.name;
			button.onclick = () => {
				for (const option of choices.children) {
					option.classList.toggle("active", option === button);
					option.setAttribute("aria-pressed", String(option === button));
				}
				selectedMarket = { asset: true, market: "cn", series: item.series, item, items };
				document.getElementById("dialogSymbol").textContent = document.getElementById("portfolioTitle").textContent;
				assetText("dialogTitle", option => option.title);
				setRange(selectedRange);
			};
			return button;
		}));
		selectedRange = 0;
		choices.firstElementChild.click();
		dialog.showModal();
	}

	function openDialog(market) {
		selectedMarket = market;
		choices.hidden = true;
		choices.replaceChildren();
		dialog.querySelector(".buy-panel").hidden = false;
		document.getElementById("dialogSymbol").textContent = `${market.region} · ${market.symbol}`;
		document.getElementById("dialogTitle").textContent = market.name;
		document.getElementById("dialogMeta").textContent = `${formatNumber(market.price)} · ${formatPercent(market.changePercent)} · ${market.date} · ${market.dataSource || "历史快照"}`;
		const metrics = document.getElementById("returnMetrics");
		metrics.replaceChildren();
		appendMetric(metrics, "当日", market.changePercent, market.market);
		appendMetric(metrics, "近1月", market.monthReturn, market.market);
		appendMetric(metrics, "近6月", market.sixMonthReturn, market.market);
		appendMetric(metrics, "近1年", market.yearReturn, market.market);
		document.getElementById("etfMeta").textContent = `${market.etfName} · ${market.etfCode} · ${market.etfDate || "快照"} ${formatNumber(market.etfPrice)}`;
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
		setRange([252, 126, 22, 0].find(days => market.series.length > days));
		dialog.showModal();
	}

	document.getElementById("dialogClose").addEventListener("click", () => dialog.close());
	dialog.addEventListener("click", event => {
		if (event.target === dialog) dialog.close();
	});
	document.getElementById("rangeControls").addEventListener("click", event => {
		const button = event.target.closest("button[data-range]");
		if (!button || !selectedMarket) return;
		setRange(Number(button.dataset.range));
	});

	window.addEventListener("hashchange", navigate);
	navigate();
})();
