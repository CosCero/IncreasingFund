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

	function chartScale(values, width, height, padding) {
		const min = Math.min(...values);
		const max = Math.max(...values);
		return {
			min, max,
			x: index => values.length > 1 ? padding + index / (values.length - 1) * (width - padding * 2) : width / 2,
			y: value => max === min ? height / 2 : padding + (max - value) / (max - min) * (height - padding * 2)
		};
	}

	function linePath(values, { x, y }) {
		return values.map((value, index) => `${index ? "L" : "M"}${x(index).toFixed(1)},${y(value).toFixed(1)}`).join(" ");
	}

	function createSparkline(market) {
		const svg = svgElement("svg", { viewBox: "0 0 240 40", class: "sparkline", "aria-hidden": "true" });
		const values = market.series.slice(-60).map(point => Number(point.close));
		svg.append(svgElement("path", {
			d: linePath(values, chartScale(values, 240, 40, 3)),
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
		const width = 840, height = 270, padding = 10;
		const values = series.map(point => Number(point.close));
		const { min, max, x, y } = chartScale(values, width, height, padding);
		const color = trendColor(values.at(-1) >= values[0], selectedMarket.market);
		const valueLabel = selectedMarket.asset ? "数值" : "收盘";
		const svg = svgElement("svg", {
			viewBox: `0 0 ${width} ${height}`, preserveAspectRatio: "none",
			tabindex: "0", role: "slider", "aria-label": `历史${valueLabel}走势图`,
			"aria-describedby": "chartHintDetails", "aria-valuemin": "1", "aria-valuemax": series.length
		});
		const plot = document.createElement("div");
		plot.className = "chart-plot";
		const axis = document.createElement("div");
		axis.className = "chart-axis";
		axis.setAttribute("aria-hidden", "true");
		const levels = max === min ? [max] : [max, max - (max - min) / 3, min + (max - min) / 3, min];
		for (const value of levels) {
			const label = document.createElement("span");
			label.textContent = formatNumber(value);
			axis.append(label);
			svg.append(svgElement("line", {
				x1: 0, y1: y(value), x2: width, y2: y(value), stroke: "var(--line)"
			}));
		}
		svg.append(svgElement("path", {
			d: linePath(values, { x, y }), fill: "none", stroke: color,
			"stroke-width": "2", "stroke-linecap": "round", "stroke-linejoin": "round",
			"vector-effect": "non-scaling-stroke"
		}));
		const guide = svgElement("line", {
			y1: padding, y2: height - padding, stroke: "var(--muted)", "stroke-dasharray": "4 4",
			"vector-effect": "non-scaling-stroke"
		});
		svg.append(guide);
		const marker = document.createElement("span");
		marker.className = "chart-marker";
		marker.style.backgroundColor = color;
		marker.setAttribute("aria-hidden", "true");
		plot.append(svg, marker);

		const dates = document.createElement("div");
		dates.className = "chart-dates";
		for (const point of series.length === 1 ? series : [series[0], series.at(-1)]) {
			const label = document.createElement("span");
			label.textContent = point.date;
			dates.append(label);
		}
		const readout = document.createElement("div");
		readout.className = "chart-readout";
		const date = document.createElement("time");
		const close = document.createElement("strong");
		readout.append(date, close);
		host.replaceChildren(readout, axis, plot, dates);

		let active = -1;
		function showPoint(index) {
			index = Math.max(0, Math.min(series.length - 1, index));
			if (index === active) return;
			active = index;
			date.dateTime = date.textContent = series[index].date;
			close.textContent = `${valueLabel} ${formatNumber(values[index])}`;
			svg.setAttribute("aria-valuenow", index + 1);
			svg.setAttribute("aria-valuetext", `${date.textContent}，${close.textContent}`);
			const pointX = x(index);
			guide.setAttribute("x1", pointX);
			guide.setAttribute("x2", pointX);
			marker.style.left = `${100 * pointX / width}%`;
			marker.style.top = `${100 * y(values[index]) / height}%`;
		}
		function inspectPointer(event) {
			const rect = svg.getBoundingClientRect();
			const offset = (event.clientX - rect.left) / rect.width * width - padding;
			showPoint(Math.round(offset / (width - 2 * padding) * (series.length - 1)));
		}
		svg.addEventListener("pointermove", event => {
			if (event.pointerType !== "touch") inspectPointer(event);
		});
		svg.addEventListener("pointerup", inspectPointer);
		svg.addEventListener("keydown", event => {
			let index;
			switch (event.key) {
				case "ArrowLeft": case "ArrowDown": index = active - 1; break;
				case "ArrowRight": case "ArrowUp": index = active + 1; break;
				case "Home": index = 0; break;
				case "End": index = series.length - 1; break;
				default: return;
			}
			event.preventDefault();
			showPoint(index);
		});
		showPoint(series.length - 1);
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
