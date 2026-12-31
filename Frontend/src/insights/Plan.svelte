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

	type ProgressMetric = {
		label: string;
		unit: string;
		total: number;
		goal: number;
		actual: number;
	};

	let isLoading = true;
	let error = "";
	let weeks: PlanWeek[] = [];
	let progressLoading = false;
	let progressError = "";
	let progress: ProgressMetric[] = [];
	let progressRange = "";
	let chartNow = new Date();

	function addDays(date: Date, count: number): Date {
		const result = new Date(date);
		result.setDate(result.getDate() + count);
		return result;
	}

	function dateKey(date: Date): string {
		return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
	}

	function parseDate(value: string, source = "plan"): Date {
		const match = typeof value === "string" && value.match(/^(\d{4})-(\d{2})-(\d{2})(?:T.*)?$/);
		if (!match) throw new Error(`The ${source} contains an invalid date.`);
		const year = Number(match[1]);
		const month = Number(match[2]) - 1;
		const day = Number(match[3]);
		const date = new Date(0);
		date.setHours(0, 0, 0, 0);
		date.setFullYear(year, month, day);
		if (date.getFullYear() !== year || date.getMonth() !== month || date.getDate() !== day) {
			throw new Error(`The ${source} contains an invalid date.`);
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
		if (/race/i.test(entry.what ?? "")) return "race";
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
	const chartTop = 20;
	const chartBottom = 240;
	const weekMilliseconds = 7 * 86400000;

	function chartTime(date: Date): number {
		return Date.UTC(date.getFullYear(), date.getMonth(), date.getDate(), date.getHours(), date.getMinutes(), date.getSeconds(), date.getMilliseconds());
	}

	function chartX(time: number, first: number, end: number, right: number): number {
		return chartLeft + (time - first) / (end - first) * (right - chartLeft);
	}

	function chartY(value: number, max: number): number {
		return max > 0 ? chartBottom - value / max * (chartBottom - chartTop) : chartBottom;
	}

	$: maxKilometers = Math.max(0, ...weeks.map((week) => week.kilometers));
	$: maxStrengthMinutes = Math.max(0, ...weeks.map((week) => week.strengthMinutes));
	$: firstWeek = weeks.length ? chartTime(weeks[0].start) : 0;
	$: lastWeek = weeks.length ? chartTime(weeks[weeks.length - 1].start) : 0;
	$: weekCount = weeks.length ? (lastWeek - firstWeek) / weekMilliseconds + 1 : 0;
	$: chartEnd = lastWeek + weekMilliseconds;
	$: chartRight = chartLeft + Math.max(510, weekCount * 42);
	$: chartWidth = chartRight + 65;
	$: todayTime = chartTime(chartNow);
	$: todayX = weeks.length && todayTime >= firstWeek && todayTime < chartEnd
		? chartX(todayTime, firstWeek, chartEnd, chartRight) : null;
	$: chartPoints = weeks.map((week) => ({
		week,
		x: chartX(chartTime(week.start), firstWeek, chartEnd, chartRight),
		runningY: chartY(week.kilometers, maxKilometers),
		strengthY: chartY(week.strengthMinutes, maxStrengthMinutes)
	}));
	$: chartWeeks = Array.from({ length: weekCount }, (_, index) => {
		const date = addDays(weeks[0].start, index * 7);
		return { date, x: chartX(chartTime(date), firstWeek, chartEnd, chartRight) };
	});

	function numberField(value: unknown, source: string): number {
		if (typeof value !== "number" || !Number.isFinite(value) || value < 0) {
			throw new Error(`The ${source} contains invalid volume data.`);
		}
		return value;
	}

	async function loadProgress(entries: PlanEntry[]): Promise<void> {
		progressLoading = true;
		try {
			const [activitiesResponse, workoutsResponse] = await Promise.all([
				fetch("/api/activities/", { method: "GET", credentials: "include" }),
				fetch("/api/workouts/", { method: "GET", credentials: "include" })
			]);
			if (activitiesResponse.status === 401 || workoutsResponse.status === 401) throw new Error("You are not logged in.");
			if (!activitiesResponse.ok || !workoutsResponse.ok) throw new Error("Could not load activity and workout progress.");
			const [activities, workouts]: [unknown, unknown] = await Promise.all([
				activitiesResponse.json(), workoutsResponse.json()
			]);
			if (!Array.isArray(activities) || !Array.isArray(workouts)) throw new Error("The activity or workout data is invalid.");

			const today = dateKey(new Date());
			const dates = entries.map((entry) => dateKey(parseDate(entry.when))).sort();
			const first = dates[0];
			const last = dates[dates.length - 1];
			const cutoff = today < last ? today : last;
			const metrics: ProgressMetric[] = [
				{ label: "Volume", unit: "km", total: 0, goal: 0, actual: 0 },
				{ label: "Climb", unit: "m", total: 0, goal: 0, actual: 0 },
				{ label: "Strength", unit: "min", total: 0, goal: 0, actual: 0 }
			];
			for (const entry of entries) {
				const values = [
					entry.kilometers == null ? 0 : numberField(entry.kilometers, "plan"),
					entry.climb == null ? 0 : numberField(entry.climb, "plan"),
					isStrength(entry) && entry.minutes != null ? numberField(entry.minutes, "plan") : 0
				];
				const plannedDate = dateKey(parseDate(entry.when));
				metrics.forEach((metric, index) => {
					metric.total += values[index];
					if (plannedDate <= today) metric.goal += values[index];
				});
			}
			for (const activity of activities) {
				if (!activity || typeof activity !== "object") throw new Error("The activity data is invalid.");
				const date = dateKey(parseDate(activity.date, "activity data"));
				if (date >= first && date <= cutoff) {
					metrics[0].actual += numberField(activity.distance, "activity data") / 1000;
					metrics[1].actual += numberField(activity.climb, "activity data");
				}
			}
			for (const workout of workouts) {
				if (!workout || typeof workout !== "object") throw new Error("The workout data is invalid.");
				const date = dateKey(parseDate(workout.date, "workout data"));
				if (date >= first && date <= cutoff) metrics[2].actual += numberField(workout.minutes, "workout data");
			}
			const dateFormat = new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short", year: "numeric" });
			progressRange = `${dateFormat.format(parseDate(first))} – ${dateFormat.format(parseDate(last))}`;
			progress = metrics;
		} catch (err) {
			progressError = err instanceof Error ? err.message : "Could not load activity and workout progress.";
		} finally {
			progressLoading = false;
		}
	}

	async function loadPlan(): Promise<void> {
		try {
			const response = await fetch("/api/plan/", { method: "GET", credentials: "include" });
			if (response.status === 401) throw new Error("You are not logged in.");
			if (!response.ok) throw new Error("Could not load the plan.");
			const payload = await response.json();
			if (!Array.isArray(payload)) throw new Error("The plan data is invalid.");
			weeks = buildWeeks(payload);
			if (weeks.length) void loadProgress(payload);
		} catch (err) {
			error = err instanceof Error ? err.message : "Could not load the plan.";
		} finally {
			isLoading = false;
		}
	}

	onMount(() => {
		void loadPlan();
		const timer = setInterval(() => { chartNow = new Date(); }, 60000);
		return () => clearInterval(timer);
	});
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
				<span class="today-legend">{todayX === null ? "Today is outside the displayed weeks" : `Today: dotted line (${formatDate(chartNow)})`}</span>
			</div>
			<p class="chart-description">Each line uses its own vertical scale. Exact weekly values are in the tables below.</p>
			<div class="chart-scroll">
				<svg class="volume-chart" viewBox={`0 0 ${chartWidth} 280`} style={`min-width: ${chartWidth}px`} role="img" aria-labelledby="plan-chart-title plan-chart-description">
					<title id="plan-chart-title">Weekly training volume</title>
					<desc id="plan-chart-description">Running distance and strength minutes by calendar week, each with its own vertical scale. {todayX === null ? "Today is outside the displayed weeks." : `A dotted vertical line marks today, ${formatDate(chartNow)}, with past time to its left and future time to its right.`} Exact values are in the weekly summaries below.</desc>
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
					{#each chartWeeks as week (dateKey(week.date))}
						<line class="grid-line" x1={week.x} x2={week.x} y1={chartTop} y2={chartBottom} />
					{/each}
					{#if todayX !== null}
						<line class="today-line" x1={todayX} x2={todayX} y1={chartTop} y2={chartBottom} />
					{/if}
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
					{#each chartWeeks as week (dateKey(week.date))}
						<text x={week.x} y="265" text-anchor="middle">W{weekNumber(week.date)}</text>
					{/each}
				</svg>
			</div>
		</article>
		<article class="week-card progress-card">
			<h3>Progress</h3>
			{#if progressLoading}
				<p class="progress-description">Loading progress...</p>
			{:else if progressError}
				<p class="progress-description" role="alert">{progressError}</p>
			{:else}
				<p class="progress-description">Plan: {progressRange}. Goals and actuals include today.</p>
				{#each progress as metric (metric.label)}
					{@const scale = Math.max(metric.total, metric.actual) || 1}
					<div class="progress-metric">
						<h4>{metric.label}</h4>
						<p class="progress-values">
							Achieved: <strong>{formatNumber(metric.actual)} {metric.unit}</strong> ·
							Goal to date: <strong>{formatNumber(metric.goal)} {metric.unit}</strong> ·
							Total planned: <strong>{formatNumber(metric.total)} {metric.unit}</strong>
						</p>
						<div class="progress-track" role="progressbar"
							aria-label={`${metric.label} achieved`}
							aria-valuemin="0" aria-valuemax={scale} aria-valuenow={metric.actual}
							aria-valuetext={`${formatNumber(metric.actual)} ${metric.unit} achieved; ${formatNumber(metric.goal)} ${metric.unit} goal to date; ${formatNumber(metric.total)} ${metric.unit} planned`}>
							<div class:strength-progress={metric.label === "Strength"} class="progress-fill" style={`width: ${metric.actual / scale * 100}%`}></div>
							<div class="progress-goal" style={`left: ${metric.goal / scale * 100}%`}></div>
						</div>
					</div>
				{/each}
				<p class="progress-description">The marker shows the goal to date. Bars scale to the larger of the total planned or achieved.</p>
			{/if}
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
	.today-legend { background: var(--import-border); }
	.chart-description { margin: 0.8rem 0; color: var(--muted-text); font-size: 0.8rem; }
	.chart-scroll { overflow-x: auto; }
	.volume-chart { display: block; width: 100%; height: auto; overflow: visible; }
	.volume-chart text { fill: var(--muted-text); font-size: 15px; }
	.grid-line { stroke: var(--import-border); stroke-width: 1; }
	.today-line { stroke: var(--muted-text); stroke-width: 2; stroke-dasharray: 2 4; }
	.running-line, .strength-line { fill: none; stroke-width: 3; }
	.running-line { stroke: #21836c; }
	.strength-line { stroke: #8d54ad; stroke-dasharray: 7 5; }
	.running-point { fill: #21836c; }
	.strength-point { fill: #8d54ad; }
	.progress-description, .progress-values { color: var(--muted-text); font-size: 0.8rem; }
	.progress-description { margin: 0.7rem 0 0; }
	.progress-metric { margin-top: 1rem; }
	.progress-metric h4 { margin: 0; font-size: 0.9rem; }
	.progress-values { margin: 0.3rem 0 0.5rem; }
	.progress-track { position: relative; height: 0.8rem; border-radius: 0.4rem; background: var(--import-border); }
	.progress-fill { height: 100%; border-radius: inherit; background: #21836c; }
	.progress-fill.strength-progress { background: #8d54ad; }
	.progress-goal { position: absolute; top: -0.2rem; bottom: -0.2rem; width: 3px; border-radius: 2px; background: var(--muted-text); transform: translateX(-50%); }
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
	.race { background: #e9c46a; color: #29210b; }
	.race .notes { color: #59491d; }
	@media (max-width: 600px) {
		.plan { gap: 0.75rem; }
		.week-card { padding: 0.75rem 0.8rem; }
		table { font-size: 0.85rem; }
		th, td { padding: 0.5rem 0.3rem; }
	}
</style>
