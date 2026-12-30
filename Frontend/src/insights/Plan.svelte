<script lang="ts">
	import { onMount } from "svelte";

	type PlanEntry = {
		when: string;
		what: string | null;
		kilometers: number | null;
		climb: number | null;
		minutes: number | null;
		notes: string | null;
	};

	type PlanDay = {
		date: Date;
		entries: PlanEntry[];
	};

	type PlanWeek = {
		key: string;
		start: Date;
		days: PlanDay[];
		kilometers: number;
		climb: number;
		strengthMinutes: number;
	};

	let isLoading = true;
	let error = "";
	let weeks: PlanWeek[] = [];

	function addDays(date: Date, count: number): Date {
		const result = new Date(date);
		result.setDate(result.getDate() + count);
		return result;
	}

	function dateKey(date: Date): string {
		return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
	}

	function parseDate(value: string): Date {
		const match = typeof value === "string" && value.match(/^(\d{4})-(\d{2})-(\d{2})(?:T.*)?$/);
		if (!match) throw new Error("The plan contains an invalid date.");
		const year = Number(match[1]);
		const month = Number(match[2]) - 1;
		const day = Number(match[3]);
		const date = new Date(0);
		date.setHours(0, 0, 0, 0);
		date.setFullYear(year, month, day);
		if (date.getFullYear() !== year || date.getMonth() !== month || date.getDate() !== day) {
			throw new Error("The plan contains an invalid date.");
		}
		return date;
	}

	function weekNumber(date: Date): number {
		const thursday = new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()));
		thursday.setUTCDate(thursday.getUTCDate() + 3);
		const firstDay = new Date(Date.UTC(thursday.getUTCFullYear(), 0, 1));
		return Math.ceil(((thursday.getTime() - firstDay.getTime()) / 86400000 + 1) / 7);
	}

	function formatDate(date: Date): string {
		return new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short" }).format(date);
	}

	function formatNumber(value: number): string {
		return new Intl.NumberFormat("en-GB", { maximumFractionDigits: 2 }).format(value);
	}

	function isStrength(entry: PlanEntry): boolean {
		return /\bstrength\b/i.test(entry.what ?? "");
	}

	function sessionClass(entry: PlanEntry): string {
		if (isStrength(entry)) return "strength";
		if (/\blong\b/i.test(entry.what ?? "") && (/\brun\b/i.test(entry.what ?? "") || entry.kilometers != null)) return "long-run";
		if (/\brun\b/i.test(entry.what ?? "") || entry.kilometers != null) return "run";
		return "";
	}

	function buildWeeks(entries: PlanEntry[]): PlanWeek[] {
		const grouped = new Map<string, PlanWeek>();
		for (const entry of entries) {
			if (!entry || typeof entry !== "object") throw new Error("The plan contains an invalid session.");
			const date = parseDate(entry.when);
			const start = addDays(date, -((date.getDay() + 6) % 7));
			const key = dateKey(start);
			let week = grouped.get(key);
			if (!week) {
				week = {
					key,
					start,
					days: Array.from({ length: 7 }, (_, index) => ({ date: addDays(start, index), entries: [] })),
					kilometers: 0,
					climb: 0,
					strengthMinutes: 0
				};
				grouped.set(key, week);
			}
			week.days[(date.getDay() + 6) % 7].entries.push(entry);
			week.kilometers += entry.kilometers ?? 0;
			week.climb += entry.climb ?? 0;
			if (isStrength(entry)) week.strengthMinutes += entry.minutes ?? 0;
		}
		return [...grouped.values()].sort((a, b) => a.key.localeCompare(b.key));
	}

	const chartLeft = 65;
	const chartRight = 575;
	const chartTop = 20;
	const chartBottom = 240;

	function weekTime(week: PlanWeek): number {
		return Date.UTC(week.start.getFullYear(), week.start.getMonth(), week.start.getDate());
	}

	function chartX(week: PlanWeek, first: number, last: number): number {
		return first === last
			? (chartLeft + chartRight) / 2
			: chartLeft + (weekTime(week) - first) / (last - first) * (chartRight - chartLeft);
	}

	function chartY(value: number, max: number): number {
		return max > 0 ? chartBottom - value / max * (chartBottom - chartTop) : chartBottom;
	}

	$: maxKilometers = Math.max(0, ...weeks.map((week) => week.kilometers));
	$: maxStrengthMinutes = Math.max(0, ...weeks.map((week) => week.strengthMinutes));
	$: firstWeek = weeks.length ? weekTime(weeks[0]) : 0;
	$: lastWeek = weeks.length ? weekTime(weeks[weeks.length - 1]) : 0;
	$: chartPoints = weeks.map((week) => ({
		week,
		x: chartX(week, firstWeek, lastWeek),
		runningY: chartY(week.kilometers, maxKilometers),
		strengthY: chartY(week.strengthMinutes, maxStrengthMinutes)
	}));
	$: chartLabels = (() => {
		const labels = chartPoints.slice(0, 1);
		for (const point of chartPoints.slice(1, -1)) {
			if (point.x - labels[labels.length - 1].x >= 100 && chartRight - point.x >= 100) {
				labels.push(point);
			}
		}
		if (chartPoints.length > 1) labels.push(chartPoints[chartPoints.length - 1]);
		return labels;
	})();

	async function loadPlan(): Promise<void> {
		try {
			const response = await fetch("/api/plan/", { method: "GET", credentials: "include" });
			if (response.status === 401) throw new Error("You are not logged in.");
			if (!response.ok) throw new Error("Could not load the plan.");
			const payload = await response.json();
			if (!Array.isArray(payload)) throw new Error("The plan data is invalid.");
			weeks = buildWeeks(payload);
		} catch (err) {
			error = err instanceof Error ? err.message : "Could not load the plan.";
		} finally {
			isLoading = false;
		}
	}

	onMount(loadPlan);
</script>

{#if isLoading}
	<p class="insights-placeholder">Loading plan...</p>
{:else if error}
	<p class="insights-placeholder">{error}</p>
{:else if weeks.length === 0}
	<p class="insights-placeholder">No plan sessions found.</p>
{:else}
	<section class="plan" aria-label="Training plan by week">
		<article class="week-card chart-card">
			<h3>Weekly training volume</h3>
			<div class="chart-legend">
				<span class="running-legend">Running: solid, left axis (0–{formatNumber(maxKilometers)} km)</span>
				<span class="strength-legend">Strength: dashed, right axis (0–{formatNumber(maxStrengthMinutes)} min)</span>
			</div>
			<p class="chart-description">Each line uses its own vertical scale. Exact weekly values are in the tables below.</p>
			<div class="chart-scroll">
				<svg class="volume-chart" viewBox="0 0 640 280" role="img" aria-labelledby="plan-chart-title plan-chart-description">
					<title id="plan-chart-title">Weekly training volume</title>
					<desc id="plan-chart-description">Running distance and strength minutes by week, each with its own vertical scale. Exact values are in the weekly summaries below.</desc>
					{#each [0, 0.5, 1] as fraction}
						{@const y = chartBottom - fraction * (chartBottom - chartTop)}
						<line class="grid-line" x1={chartLeft} x2={chartRight} y1={y} y2={y} />
						{#if fraction === 0 || maxKilometers > 0}
							<text x={chartLeft - 12} {y} text-anchor="end" dominant-baseline="middle">{formatNumber(maxKilometers * fraction)}</text>
						{/if}
						{#if fraction === 0 || maxStrengthMinutes > 0}
							<text x={chartRight + 12} {y} text-anchor="start" dominant-baseline="middle">{formatNumber(maxStrengthMinutes * fraction)}</text>
						{/if}
					{/each}
					<polyline class="running-line" points={chartPoints.map((point) => `${point.x},${point.runningY}`).join(" ")} />
					<polyline class="strength-line" points={chartPoints.map((point) => `${point.x},${point.strengthY}`).join(" ")} />
					{#each chartPoints as point (point.week.key)}
						<circle class="running-point" cx={point.x} cy={point.runningY} r="5">
							<title>{formatDate(point.week.start)}: {formatNumber(point.week.kilometers)} km</title>
						</circle>
						<rect class="strength-point" x={point.x - 4.5} y={point.strengthY - 4.5} width="9" height="9">
							<title>{formatDate(point.week.start)}: {formatNumber(point.week.strengthMinutes)} min</title>
						</rect>
					{/each}
					{#each chartLabels as point (point.week.key)}
						<text x={point.x} y="265" text-anchor="middle">{formatDate(point.week.start)}</text>
					{/each}
				</svg>
			</div>
		</article>
		{#each weeks as week (week.key)}
			<article class="week-card">
				<details open={addDays(week.start, 7) > new Date()}>
					<summary><h3>Week {weekNumber(week.start)} · {formatDate(week.start)}{week.start.getFullYear() !== addDays(week.start, 6).getFullYear() ? ` ${week.start.getFullYear()}` : ""} – {formatDate(addDays(week.start, 6))} {addDays(week.start, 6).getFullYear()}</h3></summary>
					<p class="summary">Running: <strong>{formatNumber(week.kilometers)} km · {formatNumber(week.climb)} m ↑</strong> · Strength: <strong>{formatNumber(week.strengthMinutes)} min</strong></p>
					<table>
						<thead>
							<tr><th scope="col">Day</th><th scope="col">Session</th><th scope="col">Volume</th></tr>
						</thead>
						<tbody>
							{#each week.days as day (dateKey(day.date))}
								{#each day.entries.length ? day.entries : [null] as entry, index}
									<tr class={entry ? sessionClass(entry) : ""}>
										{#if index === 0}
											<th scope="rowgroup" rowspan={Math.max(day.entries.length, 1)} class="day">
												{new Intl.DateTimeFormat("en-GB", { weekday: "short" }).format(day.date)}<br />{formatDate(day.date)}
											</th>
										{/if}
										<td>
											{entry?.what?.trim() || (entry ? "Session" : "Rest")}
											{#if entry?.notes?.trim()}<span class="notes">{entry.notes}</span>{/if}
										</td>
										<td class="volume">
											{#if entry && (entry.kilometers != null || entry.climb != null || entry.minutes != null)}
												{#if entry.kilometers != null}<span>{formatNumber(entry.kilometers)} km</span>{/if}
												{#if entry.climb != null}<span>{formatNumber(entry.climb)} m ↑</span>{/if}
												{#if entry.minutes != null}<span>{formatNumber(entry.minutes)} min</span>{/if}
											{:else}—{/if}
										</td>
									</tr>
								{/each}
							{/each}
						</tbody>
					</table>
				</details>
			</article>
		{/each}
	</section>
{/if}

<style>
	.plan { display: grid; gap: 0.9rem; }
	.week-card {
		min-width: 0;
		padding: 0.85rem 0.95rem;
		border: 1px solid var(--import-border);
		border-radius: 10px;
		background: var(--import-bg);
	}
	h3 { margin: 0; font-size: 1rem; }
	details > summary { cursor: pointer; }
	details > summary h3 { display: inline; }
	.chart-legend { display: flex; flex-wrap: wrap; gap: 0.4rem; margin-top: 1.8rem; font-size: 0.75rem; }
	.chart-legend span { padding: 0.4rem 0.5rem; border-radius: 4px; }
	.running-legend { background: color-mix(in srgb, #56b79c 35%, var(--import-bg)); }
	.strength-legend { background: color-mix(in srgb, #9868d1 30%, var(--import-bg)); }
	.chart-description { margin: 0.8rem 0; color: var(--muted-text); font-size: 0.8rem; }
	.chart-scroll { overflow-x: auto; }
	.volume-chart { display: block; width: 100%; min-width: 480px; height: auto; overflow: visible; }
	.volume-chart text { fill: var(--muted-text); font-size: 15px; }
	.grid-line { stroke: var(--import-border); stroke-width: 1; }
	.running-line, .strength-line { fill: none; stroke-width: 3; }
	.running-line { stroke: #21836c; }
	.strength-line { stroke: #8d54ad; stroke-dasharray: 7 5; }
	.running-point { fill: #21836c; }
	.strength-point { fill: #8d54ad; }
	.summary { margin: 0.45rem 0 0.8rem; color: var(--muted-text); font-size: 0.86rem; }
	table { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: 0.9rem; }
	th, td { padding: 0.55rem 0.45rem; text-align: left; vertical-align: middle; overflow-wrap: anywhere; }
	thead th { padding-top: 0; padding-bottom: 0.2rem; color: var(--muted-text); font-size: 0.75rem; }
	thead th:first-child { width: 28%; }
	thead th:last-child { width: 25%; text-align: right; }
	tbody tr { border-bottom: 2px solid var(--import-bg); }
	.day { vertical-align: top; font-weight: 700; }
	.volume { text-align: right; font-variant-numeric: tabular-nums; }
	.volume span, .notes { display: block; }
	.notes { margin-top: 0.25rem; font-size: 0.8rem; color: var(--muted-text); white-space: pre-wrap; }
	.strength { background: color-mix(in srgb, #9868d1 28%, var(--import-bg)); }
	.run { background: color-mix(in srgb, #56b79c 28%, var(--import-bg)); }
	.long-run { background: color-mix(in srgb, #3b9e86 55%, var(--import-bg)); }
	@media (max-width: 600px) {
		.plan { gap: 0.75rem; }
		.week-card { padding: 0.75rem 0.8rem; }
		table { font-size: 0.85rem; }
		th, td { padding: 0.5rem 0.3rem; }
	}
</style>
