(() => {
	"use strict";
	const byId = id => document.getElementById(id);
	let history, otc, showDetails, curve, sleeve;
	const priceKeys = ["nasdaq", "dividend", "dividendTotal", "gold", "longBond", "cash"];
	const assets = [
		{ name: "股票", color: "#5089da" },
		{ name: "黄金", color: "#cc9223" },
		{ name: "长期国债", color: "#9874d7" },
		{ name: "现金", color: "#429cb5" }
	];
	const percent = value => value == null ? "—" : `${(value * 100).toFixed(2)}%`;
	const start = byId("start"), end = byId("end"), reinvest = byId("reinvest");
	const views = [...byId("views").querySelectorAll("button")];
	let viewIndex = 0, events = [], selected = 0, timer, showLegend;
	const money = new Intl.NumberFormat("zh-CN", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format;
	const action = v => Math.abs(v) < .005 ? "不变" : `${v > 0 ? "买入" : "卖出"} ${money(Math.abs(v))}`;
	const direction = v => Math.abs(v) < .005 ? "" : v > 0 ? "buy" : "sell";

	function calculate(days, dividend, threshold) {
		const first = days[0], last = days.at(-1);
		// A custom end date is not a rebalance unless it closes a calendar year.
		const nextDate = history.find(d => d.date > last.date)?.date;
		const endsYear = last.date.endsWith("-12-31") || (nextDate && nextDate.slice(0, 4) !== last.date.slice(0, 4));
		const years = [], curve = [], returns = [], steps = [];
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
			const weights = ratios.map(r => r / sum);
			const amounts = ratios.map(r => capital * 2500 * r);
			// Division can put an exact boundary one floating-point step inside the band.
			const trigger = threshold ? weights.findIndex(w => w <= .15 + Number.EPSILON || w >= .35 - Number.EPSILON) : -1;
			const rebalance = index > 0 && (threshold
				? trigger >= 0
				: yearEnd && (day !== last || endsYear));
			curve.push({ date: day.date, value, prices, weights, amounts, rebalance });
			const switched = index > 0 && day.holding !== days[index - 1].holding;
			if (!index || rebalance || switched || day === last) {
				const reason = !index ? "初始建仓" : trigger >= 0 ? `${assets[trigger].name} ${percent(weights[trigger])} 触发阈值`
					: rebalance ? "年末再平衡"
					: switched ? "股票换仓" : "期末估值";
				const total = value * 10000;
				const changes = amounts.map(amount => {
					const before = index ? amount : 0;
					const after = rebalance ? total / 4 : amount;
					return { before, after, change: after - before };
				});
				const nasdaq = capital * 1500 * day.nasdaq / base.nasdaq;
				const sleeveValue = amounts[0] - nasdaq;
				const holding = day.holding ?? "红利低波";
				const notes = [];
				if (switched) notes.push(`${day.signal} · ${days[index - 1].holding} → ${holding}：${money(sleeveValue)} 元`);
				if (!index || rebalance) notes.push(`纳指 ${action(total * .15 - (index ? nasdaq : 0))}，${holding} ${action(total * .10 - (index ? sleeveValue : 0))}`);
				steps.push({ index, date: day.date, reason, rebalance, switched, total, changes, note: notes.join("；") });
			}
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
		return { curve, years, contributions, steps, total: capital - 1, annual, drawdown, volatility };
	}

	function renderTrades(steps) {
		const body = byId("trades");
		body.replaceChildren();
		const switches = steps.filter(s => s.switched).length;
		byId("tradeCount").textContent = `· 再平衡 ${steps.filter(s => s.rebalance).length} 次`
			+ (switches ? ` · 股票换仓 ${switches} 次` : "");
		steps.forEach(({ date, reason, total, changes, note }, i) => {
			const row = body.insertRow();
			const label = row.insertCell();
			const title = document.createElement("strong");
			title.textContent = date;
			label.append(title, reason);
			row.insertCell().textContent = money(total);
			for (const { before, after, change } of changes) {
				const cell = row.insertCell();
				const delta = document.createElement("span");
				delta.textContent = action(change);
				delta.className = direction(change);
				const balance = document.createElement("strong");
				balance.textContent = money(after);
				cell.append(i ? `${money(before)} (${percent(before / total)})` : "0.00", delta, balance);
			}
			if (note) {
				const detail = body.insertRow().insertCell();
				detail.colSpan = 6;
				detail.textContent = note;
			}
		});
	}

	const timeline = byId("timeline"), play = byId("playSteps");
	const cards = assets.map(asset => {
		const card = byId("changeCard").content.firstElementChild.cloneNode(true);
		card.style.setProperty("--dot", asset.color);
		card.querySelector("strong").textContent = asset.name;
		byId("changes").append(card);
		return card;
	});
	function pause() {
		clearInterval(timer);
		timer = null;
		play.textContent = "播放";
	}
	function selectStep(i, playing = false) {
		if (!playing || i === events.length - 1) pause();
		selected = i;
		const event = events[i];
		showLegend(event.index);
		byId("previousStep").disabled = !i;
		byId("nextStep").disabled = i === events.length - 1;
		for (const button of document.querySelectorAll("#timeline button, #curve button")) {
			button.setAttribute("aria-pressed", String(Number(button.value) === i));
		}
		const current = timeline.children[i];
		timeline.scrollLeft = current.offsetLeft - (timeline.clientWidth - current.offsetWidth) / 2;
		byId("stepTitle").textContent = `${event.date} · ${event.reason}`;
		byId("stepTotal").textContent = `初始 ¥10,000  →  总资产 ¥${money(event.total)}`;
		byId("stepNote").textContent = event.note || "仅估值，未调仓。";
		event.changes.forEach(({ before, after, change }, j) => {
			const card = cards[j], delta = card.querySelector("b");
			delta.textContent = action(change);
			delta.className = direction(change);
			const bars = card.querySelectorAll("i"), labels = card.querySelectorAll("span");
			[before, after].forEach((amount, k) => {
				labels[k].textContent = `${money(amount)} · ${percent(amount / event.total)}`;
				bars[k].style.width = percent(amount / event.total);
			});
		});
	}
	function eventButton(event, i, marker) {
		const button = document.createElement("button");
		button.type = "button";
		button.value = i;
		button.title = `${event.date} · ${event.reason}`;
		button.setAttribute("aria-label", button.title);
		button.setAttribute("aria-pressed", String(selected === i));
		if (marker) button.style.left = percent(event.index / (curve.length - 1));
		else button.textContent = event.date;
		button.onclick = () => selectStep(i);
		return button;
	}
	byId("previousStep").onclick = () => selectStep(selected - 1);
	byId("nextStep").onclick = () => selectStep(selected + 1);
	play.onclick = () => {
		if (timer) return pause();
		if (selected === events.length - 1) selectStep(0);
		play.textContent = "暂停";
		timer = setInterval(() => selectStep(selected + 1, true), 3000);
	};
	window.addEventListener("hashchange", pause);
	document.addEventListener("visibilitychange", () => { if (document.hidden) pause(); });

	function draw(curve) {
		const host = byId("curve");
		host.replaceChildren();
		const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
		svg.setAttribute("viewBox", "0 0 800 260");
		svg.setAttribute("preserveAspectRatio", "none");
		const weights = viewIndex === 2, amounts = viewIndex === 3;
		const field = ["value", "prices", "weights", "amounts"][viewIndex];
		const lines = viewIndex ? assets.map((asset, i) => ({
			...asset, values: curve.map(day => day[field][i])
		})) : [{ name: "组合净值", color: "var(--accent)", values: curve.map(day => day.value) }];
		host.setAttribute("aria-label", views[viewIndex].textContent);
		const threshold = byId("rebalance").value === "threshold";
		byId("chartHint").textContent = (weights ? `目标 25%${threshold ? " · 触发线 15% / 35%" : ""}。` : "")
			+ (weights || amounts ? "调仓日显示操作前数值，竖线表示调仓变化。" : "")
			+ (events.some(e => e.rebalance || e.switched) ? "点击图上圆点查看调仓。" : "区间内未调仓。");
		const values = lines.flatMap(line => line.values);
		const min = weights ? Math.min(.10, ...values) : Math.min(...values);
		const max = weights ? Math.max(.40, ...values) : Math.max(...values);
		const spread = max - min || 1;
		const y = value => (260 * (max - value) / spread).toFixed(2);
		if (weights) {
			for (const level of threshold ? [.15, .25, .35] : [.25]) {
				const guide = document.createElementNS(svg.namespaceURI, "path");
				guide.setAttribute("d", `M0,${y(level)}H800`);
				guide.setAttribute("stroke", level === .25 ? "var(--muted)" : "var(--amber)");
				guide.setAttribute("stroke-dasharray", "5 4");
				svg.append(guide);
			}
		}
		for (let i = 0; i <= 4; i++) {
			const label = document.createElement("span");
			label.style.top = `${i * 25}%`;
			const value = max - spread * i / 4;
			label.textContent = weights ? `${(value * 100).toFixed(1)}%` : value.toFixed(amounts ? 0 : 2);
			host.append(label);
		}
		for (const line of lines) {
			const path = document.createElementNS(svg.namespaceURI, "path");
			path.setAttribute("d", line.values.map((value, i) => {
				const reset = curve[i].rebalance && (weights || amounts)
					? `V${y(weights ? .25 : curve[i].value * 2500)}` : "";
				return `${i ? "L" : "M"}${(800 * i / (curve.length - 1)).toFixed(2)},${y(value)}${reset}`;
			}).join(" "));
			path.setAttribute("stroke", line.color);
			path.setAttribute("fill", "none");
			path.setAttribute("stroke-width", "1.6");
			path.setAttribute("vector-effect", "non-scaling-stroke");
			svg.append(path);
		}
		host.append(svg);
		events.forEach((event, i) => {
			if (event.rebalance || event.switched) host.append(eventButton(event, i, true));
		});
		showLegend = index => {
			byId("legend").replaceChildren(curve[index].date, ...lines.map(line => {
				const item = document.createElement("span");
				item.style.setProperty("--dot", line.color);
				const v = line.values[index];
				item.textContent = `${line.name} ${weights ? percent(v) : amounts ? `¥${money(v)}` : v.toFixed(3)}`;
				return item;
			}));
		};
		svg.onpointermove = event => {
			const rect = svg.getBoundingClientRect();
			const fraction = Math.max(0, Math.min(1, (event.clientX - rect.left) / rect.width));
			showLegend(Math.round(fraction * (curve.length - 1)));
		};
		svg.onpointerleave = () => showLegend(events[selected].index);
		showLegend(events[selected].index);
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
		pause();
		const days = history.filter(day => day.date >= start.value && day.date <= end.value);
		const valid = byId("settings").checkValidity() && days.length >= 2;
		byId("results").hidden = !valid;
		byId("portfolioError").textContent = valid ? "" : "请在可用范围内选择至少两个共同交易日。";
		byId("coverage").textContent = valid ? `已选区间 ${days[0].date} → ${days.at(-1).date} · ${days.length} 日`
			: `可用范围 ${start.min} → ${end.max}`;
		for (const tile of byId("allocations").children) tile.disabled = !valid;
		const threshold = byId("rebalance").value === "threshold";
		byId("rule").textContent = threshold
			? "股票合并判断。任一大类收盘占比 ≤15% 或 ≥35% 时，四类恢复至各 25%，股票恢复为 15% + 10%。年末不额外调仓。"
			: "每年最后一个共同交易日收盘后，四类恢复至各 25%，股票恢复为 15% + 10%。";
		if (!valid) return;
		const nasdaq = otc ? "国泰纳斯达克 100（160213）" : "纳指 ETF（513100）";
		const dividend = otc ? "华泰柏瑞红利低波 ETF 联接 A（007466）"
			: `${sleeve?.name ?? "红利低波指数"}（${reinvest.checked ? "H20269" : "H30269"}）`;
		const otherInstruments = otc ? [
			"国泰黄金 ETF 联接 A（000218）", "南方中债 7–10 年国开债 A（006961）", "天弘余额宝货币（000198）"
		] : [
			"黄金 ETF（518880）", "30 年期国债指数（931080）", "银华日利（511880）"
		];
		const instruments = [`${nasdaq} 15% + ${dividend} 10%`, ...otherInstruments];
		byId("instruments").replaceChildren(...assets.map((asset, i) => {
			const row = document.createElement("p");
			const label = document.createElement("strong");
			label.textContent = asset.name;
			row.append(label, ` · ${instruments[i]}`);
			return row;
		}));
		byId("method").textContent = (otc
			? "长期国债类以 7–10 年国开债基金替代，并非国债。按基金净值模拟分红再投资，货币基金按万份收益复投。未模拟净值披露延迟、申赎限制和到账时间。"
			: "场内基金按后复权收盘价计算，含溢折价；指数发布前为回溯值。")
			+ (reinvest.checked ? "" : "红利低波不计现金分红。") + (sleeve?.description ?? "");
		const dividendKey = reinvest.checked ? "dividendTotal" : "dividend";
		const result = calculate(days, dividendKey, threshold);
		renderTrades(result.steps);
		assets.forEach((asset, i) => {
			byId("allocations").children[i].onclick = () => {
				const items = [{
					name: i === 0 ? "股票合计" : asset.name,
					title: otc && i === 0 ? "股票 · 纳指（160213）15% + 红利低波（007466）10%" : `${asset.name} · ${instruments[i]}`,
					series: result.curve.map(day => ({ date: day.date, close: day.prices[i] }))
				}];
				if (i === 0) {
					items.push({
						name: "纳斯达克 100 · 15%", title: nasdaq,
						series: days.map(day => ({ date: day.date, close: day.nasdaq }))
					}, {
						name: `${sleeve?.name ?? "红利低波"} · 10%`, title: `${dividend} · ${reinvest.checked ? "分红再投资" : "不计分红"}`,
						series: days.map(day => ({ date: day.date, close: day[dividendKey] }))
					});
				}
				showDetails(items);
			};
		});
		for (const metric of ["total", "annual", "drawdown", "volatility"]) {
			byId(metric).textContent = percent(result[metric]);
		}
		curve = result.curve;
		events = result.steps;
		selected = events.length - 1;
		timeline.replaceChildren(...events.map((event, i) => eventButton(event, i, false)));
		draw(curve);
		selectStep(selected);
		table("years", result.years.reverse().map(([year, ...values]) => [year, ...values.map(percent)]));
		table("contributions", assets.map((asset, i) => [asset.name, "25%",
			percent(result.curve.at(-1).prices[i] - 1), (result.contributions[i] * 100).toFixed(2)]));
	}

	window.showPortfolio = (isOtc, openDetails) => {
		showDetails = openDetails;
		if (otc === isOtc && history?.length >= 2 && !byId("settings").hidden) return history.at(-1).date;
		otc = isOtc;
		sleeve = otc ? null : window.PORTFOLIO_EXCHANGE_SLEEVE;
		history = otc ? window.PORTFOLIO_OTC_DATA : window.PORTFOLIO_EXCHANGE_DATA;
		const invalid = !Array.isArray(history) || history.length < 2 || !history.every((day, i) =>
			/^\d{4}-\d{2}-\d{2}$/.test(day?.date) && Number.isFinite(Date.parse(day.date))
			&& new Date(day.date).toISOString().slice(0, 10) === day.date
			&& (!i || day.date > history[i - 1].date)
			&& priceKeys.every(key => Number.isFinite(day[key]) && day[key] > 0));
		byId("settings").hidden = invalid;
		if (invalid) {
			byId("results").hidden = true;
			byId("coverage").textContent = "";
			byId("portfolioError").textContent = "组合历史数据不可用，请检查数据快照。";
			return null;
		}
		const details = [`纳斯达克 100 15% + ${sleeve?.name ?? "红利低波"} 10%`, otc ? "黄金 ETF 联接" : "黄金 ETF",
			otc ? "7–10 年国开债" : "30 年国债", otc ? "天弘余额宝 · 货币基金" : "银华日利 · 货币基金"];
		byId("allocations").replaceChildren(...assets.map((asset, i) => {
			const tile = document.createElement("button");
			tile.type = "button";
			tile.setAttribute("aria-label", `查看${asset.name}详情`);
			tile.style.setProperty("--dot", asset.color);
			const weight = document.createElement("strong");
			weight.textContent = "25%";
			const detail = document.createElement("small");
			detail.textContent = details[i];
			tile.append(asset.name, weight, detail);
			return tile;
		}));
		start.min = end.min = start.defaultValue = start.value = history[0].date;
		start.max = end.max = end.defaultValue = end.value = history.at(-1).date;
		render();
		return end.max;
	};
	byId("settings").onchange = render;
	byId("settings").onreset = () => requestAnimationFrame(() => {
		if (byId("settings").hidden) return;
		selectView(0);
		render();
	});
	function selectView(i) {
		viewIndex = i;
		for (const view of views) {
			view.classList.toggle("active", views[i] === view);
			view.setAttribute("aria-pressed", String(views[i] === view));
		}
	}
	views.forEach((button, i) => button.onclick = () => {
		selectView(i);
		draw(curve);
	});
})();
