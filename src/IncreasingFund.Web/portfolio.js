(() => {
	"use strict";
	const byId = id => document.getElementById(id);
	const history = window.PORTFOLIO_DATA;
	const assets = [
		{ name: "股票", detail: "纳斯达克 100 15% + 红利低波 10%", color: "#5089da" },
		{ name: "黄金", detail: "黄金 ETF", color: "#cc9223" },
		{ name: "债券", detail: "30 年国债", color: "#9874d7" },
		{ name: "现金", detail: "银华日利 · 货币基金", color: "#429cb5" }
	];
	const percent = value => value == null ? "—" : `${(value * 100).toFixed(2)}%`;
	const start = byId("start"), end = byId("end"), reinvest = byId("reinvest");
	const views = [...byId("views").querySelectorAll("button")];
	let compare = false;

	function calculate(days, dividend, threshold) {
		const first = days[0], last = days.at(-1);
		const years = [], curve = [], returns = [];
		const contributions = assets.map(() => 0);
		let base = first, capital = 1, previous = 1, peak = 1, drawdown = 0;
		let basePrices = assets.map(() => 1);
		let yearPrices = basePrices, yearValue = 1;
		days.forEach((day, index) => {
			const ratios = [
				.6 * day.nasdaq / base.nasdaq + .4 * day[dividend] / base[dividend],
				day.gold / base.gold, day.longBond / base.longBond, day.cash / base.cash
			];
			const sum = ratios.reduce((total, ratio) => total + ratio, 0);
			const value = capital * sum / 4;
			const prices = ratios.map((ratio, i) => basePrices[i] * ratio);
			curve.push({ date: day.date, value, prices });
			if (index) returns.push(value / previous - 1);
			previous = value;
			peak = Math.max(peak, value);
			drawdown = Math.min(drawdown, value / peak - 1);

			// Reporting a calendar year must not reset holdings in threshold mode.
			const year = day.date.slice(0, 4);
			const yearEnd = year !== days[index + 1]?.date.slice(0, 4);
			if (yearEnd && index) {
				years.push([year, value / yearValue - 1, ...prices.map((price, i) => price / yearPrices[i] - 1)]);
				yearPrices = prices;
				yearValue = value;
			}
			const rebalance = threshold
				? ratios.some(ratio => ratio / sum <= .15 || ratio / sum >= .35)
				: yearEnd;
			if (rebalance || day === last) {
				ratios.forEach((ratio, i) => contributions[i] += capital / 4 * (ratio - 1));
				base = day;
				basePrices = prices;
				capital = value;
			}
		});
		const elapsed = (Date.parse(last.date) - Date.parse(first.date)) / 86400000;
		const annual = capital ** (365.2425 / elapsed) - 1;
		const mean = returns.reduce((sum, r) => sum + r, 0) / returns.length;
		const varianceSum = returns.reduce((sum, r) => sum + (r - mean) ** 2, 0);
		const volatility = returns.length > 1 ? Math.sqrt(252 * varianceSum / (returns.length - 1)) : null;
		return { curve, years, contributions, total: capital - 1, annual, drawdown, volatility };
	}

	function draw(curve) {
		const host = byId("curve");
		host.replaceChildren();
		const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
		svg.setAttribute("viewBox", "0 0 800 260");
		svg.setAttribute("preserveAspectRatio", "none");
		const lines = compare ? assets.map((asset, i) => ({
			...asset, values: curve.map(day => day.prices[i])
		})) : [{ name: "组合净值", color: "var(--accent)", values: curve.map(day => day.value) }];
		const values = lines.flatMap(line => line.values);
		const min = Math.min(...values), max = Math.max(...values);
		const spread = max - min || 1;
		for (let i = 0; i <= 4; i++) {
			const label = document.createElement("span");
			label.style.top = `${i * 25}%`;
			label.textContent = (max - spread * i / 4).toFixed(2);
			host.append(label);
		}
		for (const line of lines) {
			const path = document.createElementNS(svg.namespaceURI, "path");
			path.setAttribute("d", line.values.map((value, i) =>
				`${i ? "L" : "M"}${(800 * i / (curve.length - 1)).toFixed(2)},${(260 * (max - value) / spread).toFixed(2)}`).join(" "));
			path.setAttribute("stroke", line.color);
			path.setAttribute("fill", "none");
			path.setAttribute("stroke-width", "1.6");
			path.setAttribute("vector-effect", "non-scaling-stroke");
			svg.append(path);
		}
		host.append(svg);
		function show(index) {
			byId("legend").replaceChildren(curve[index].date, ...lines.map(line => {
				const item = document.createElement("span");
				item.style.setProperty("--dot", line.color);
				item.textContent = `${line.name} ${line.values[index].toFixed(3)}`;
				return item;
			}));
		}
		svg.onpointermove = event => {
			const rect = svg.getBoundingClientRect();
			const fraction = Math.max(0, Math.min(1, (event.clientX - rect.left) / rect.width));
			show(Math.round(fraction * (curve.length - 1)));
		};
		svg.onpointerleave = () => show(curve.length - 1);
		show(curve.length - 1);
	}

	function table(id, rows) {
		const body = byId(id);
		body.replaceChildren();
		for (const cells of rows) {
			const row = body.insertRow();
			for (const text of cells) row.insertCell().textContent = text;
		}
	}

	function render() {
		const days = history.filter(day => day.date >= start.value && day.date <= end.value);
		const valid = byId("settings").checkValidity() && days.length >= 2;
		byId("results").hidden = !valid;
		byId("portfolioError").textContent = valid ? "" : "请在可用范围内选择至少两个共同交易日。";
		byId("coverage").textContent = valid ? `${days[0].date} → ${days.at(-1).date} · ${days.length} 日`
			: `可用范围 ${start.min} → ${end.max}`;
		if (!valid) return;
		const threshold = byId("rebalance").value === "threshold";
		byId("rule").textContent = threshold
			? "股票合并判断。任一大类收盘占比 ≤15% 或 ≥35% 时，四类恢复至各 25%，股票恢复为 15% + 10%。年末不额外调仓。"
			: "每年最后一个共同交易日收盘后，四类恢复至各 25%，股票恢复为 15% + 10%。";
		byId("dividendSource").textContent = reinvest.checked ? "H20269 全收益" : "H30269 价格（不计分红）";
		const result = calculate(days, reinvest.checked ? "dividendTotal" : "dividend", threshold);
		for (const metric of ["total", "annual", "drawdown", "volatility"]) {
			byId(metric).textContent = percent(result[metric]);
		}
		draw(result.curve);
		table("years", result.years.reverse().map(([year, ...values]) => [year, ...values.map(percent)]));
		table("contributions", assets.map((asset, i) => [asset.name, "25%",
			percent(result.curve.at(-1).prices[i] - 1), (result.contributions[i] * 100).toFixed(2)]));
	}

	for (const asset of assets) {
		const tile = document.createElement("div");
		tile.style.setProperty("--dot", asset.color);
		const weight = document.createElement("strong");
		weight.textContent = "25%";
		const detail = document.createElement("small");
		detail.textContent = asset.detail;
		tile.append(asset.name, weight, detail);
		byId("allocations").append(tile);
	}
	if (!history || history.length < 2 || !history.every(day => day.cash > 0)) {
		byId("portfolioError").textContent = "组合历史数据不可用，请检查数据快照。";
		byId("settings").hidden = true;
		return;
	}
	start.min = end.min = start.defaultValue = history[0].date;
	start.max = end.max = end.defaultValue = history.at(-1).date;
	byId("settings").onchange = render;
	byId("settings").onreset = () => requestAnimationFrame(() => views[0].click());
	views.forEach((button, i) => button.onclick = () => {
		compare = i === 1;
		for (const view of views) {
			view.classList.toggle("active", button === view);
			view.setAttribute("aria-pressed", String(button === view));
		}
		render();
	});
	render();
})();
