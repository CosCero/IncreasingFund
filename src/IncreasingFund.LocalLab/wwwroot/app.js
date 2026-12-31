(() => {
	"use strict";
	const byId = id => document.getElementById(id);
	const colors = ["#42d89b", "#6fa8ff"];
	const format = value => value == null ? "—" : new Intl.NumberFormat("zh-CN", { maximumFractionDigits: 3 }).format(value);
	const percent = value => value == null ? "—" : `${value >= 0 ? "+" : ""}${value.toFixed(2)}%`;

	function sourceOverrides(side) {
		return {
			tencentCode: byId(`${side}Tencent`).value.trim(),
			eastMoneyCode: byId(`${side}EastMoney`).value.trim(),
			csIndexCode: byId(`${side}CsIndex`).value.trim()
		};
	}

	async function probe(code, side) {
		const params = new URLSearchParams({ code, market: byId("market").value, start: byId("startDate").value });
		Object.entries(sourceOverrides(side)).forEach(([key, value]) => { if (value) params.set(key, value); });
		const response = await fetch(`/api/probe?${params}`);
		const body = await response.json();
		if (!response.ok) throw new Error(body.error || `HTTP ${response.status}`);
		return body;
	}

	function preferredProbe(result) {
		return result.probes.filter(item => item.success).sort((left, right) => right.count - left.count)[0] || null;
	}

	function renderSummary(host, result, preferred) {
		host.replaceChildren();
		const title = document.createElement("h2");
		title.textContent = result.code;
		const value = document.createElement("strong");
		value.textContent = preferred ? format(preferred.lastClose) : "无可用数据";
		const coverage = document.createElement("span");
		coverage.textContent = preferred ? `${preferred.source} · ${preferred.firstDate} → ${preferred.lastDate}` : "三个数据源均失败";
		host.append(title, value, coverage);
	}

	function renderProbes(host, result) {
		host.replaceChildren();
		result.probes.forEach(item => {
			const row = document.createElement("div");
			row.className = "probe";
			const name = document.createElement("strong");
			name.textContent = item.source;
			const state = document.createElement("span");
			state.className = item.success ? "ok" : item.skipped ? "" : "fail";
			state.textContent = item.success ? `成功 · ${item.elapsedMs}ms` : item.skipped ? "不适用" : "失败";
			const detail = document.createElement("small");
			detail.textContent = item.success ? `${item.count}点 · ${item.firstDate} → ${item.lastDate} · 最新 ${format(item.lastClose)}` : item.error;
			row.append(name, state, detail);
			host.append(row);
		});
	}

	function alignedSeries(left, right) {
		const rightMap = new Map(right.series.map(point => [point.date, Number(point.close)]));
		const rows = left.series.filter(point => rightMap.has(point.date)).map(point => [point.date, Number(point.close), rightMap.get(point.date)]);
		if (rows.length < 2) return [];
		const bases = [rows[0][1], rows[0][2]];
		return rows.map(row => [row[0], row[1] / bases[0] * 100, row[2] / bases[1] * 100]);
	}

	function svgElement(name, attributes = {}) {
		const element = document.createElementNS("http://www.w3.org/2000/svg", name);
		Object.entries(attributes).forEach(([key, value]) => element.setAttribute(key, value));
		return element;
	}

	function renderChart(rows, labels) {
		const host = byId("chart");
		host.replaceChildren();
		const legend = byId("legend");
		legend.replaceChildren();
		if (rows.length < 2) return;
		const values = rows.flatMap(row => row.slice(1));
		const min = Math.min(...values), max = Math.max(...values), spread = max - min || 1;
		const svg = svgElement("svg", { viewBox: "0 0 1000 360", preserveAspectRatio: "none" });
		for (let i = 0; i < 5; i++) svg.append(svgElement("line", { x1: "0", y1: String(20 + i * 80), x2: "1000", y2: String(20 + i * 80), stroke: "#263833" }));
		[1, 2].forEach((column, colorIndex) => {
			const path = rows.map((row, index) => {
				const x = index / (rows.length - 1) * 1000;
				const y = 15 + (max - row[column]) / spread * 330;
				return `${index ? "L" : "M"}${x.toFixed(1)},${y.toFixed(1)}`;
			}).join(" ");
			svg.append(svgElement("path", { d: path, fill: "none", stroke: colors[colorIndex], "stroke-width": "3", "vector-effect": "non-scaling-stroke" }));
		});
		host.append(svg);
		legend.replaceChildren(...labels.map((label, index) => {
			const item = document.createElement("span"); item.textContent = label; item.style.setProperty("--legend", colors[index]); return item;
		}));
	}

	function renderComparison(rows, labels) {
		const host = byId("comparisonSummary");
		host.replaceChildren();
		const title = document.createElement("h2"); title.textContent = "共同交易日对比";
		const value = document.createElement("strong"); value.textContent = rows.length ? `${rows.length} 点` : "无法对齐";
		const detail = document.createElement("span");
		if (rows.length) {
			const leftReturn = rows.at(-1)[1] - 100, rightReturn = rows.at(-1)[2] - 100;
			detail.textContent = `${labels[0]} ${percent(leftReturn)} · ${labels[1]} ${percent(rightReturn)}`;
		} else detail.textContent = "请选择有重叠日期的成功数据源";
		host.append(title, value, detail);
	}

	byId("queryForm").addEventListener("submit", async event => {
		event.preventDefault();
		const button = byId("submitButton"), status = byId("status");
		byId("results").hidden = true;
		button.disabled = true; status.textContent = "正在并行测试 6 个接口请求…";
		try {
			const [left, right] = await Promise.all([probe(byId("leftCode").value.trim(), "left"), probe(byId("rightCode").value.trim(), "right")]);
			const leftPreferred = preferredProbe(left), rightPreferred = preferredProbe(right);
			renderSummary(byId("leftSummary"), left, leftPreferred); renderSummary(byId("rightSummary"), right, rightPreferred);
			renderProbes(byId("leftProbes"), left); renderProbes(byId("rightProbes"), right);
			byId("leftProbeTitle").textContent = `${left.code} 数据源`; byId("rightProbeTitle").textContent = `${right.code} 数据源`;
			const rows = leftPreferred && rightPreferred ? alignedSeries(leftPreferred, rightPreferred) : [];
			renderComparison(rows, [left.code, right.code]); renderChart(rows, [left.code, right.code]);
			byId("results").hidden = false; status.textContent = "查询完成";
		} catch (error) { status.textContent = `查询失败：${error.message}`; }
		finally { button.disabled = false; }
	});
})();
