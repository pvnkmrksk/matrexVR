# Recording finalization scaling

All six requested stages (1, 5, 15, 30, 60 and 120 minutes) and their six 15-second B witnesses passed independent source/ZIP audits. This report fits actual stored bytes, not requested acquisition duration. The measured-range primary result is approximately byte-proportional: `T_service = 0.297 + 94.761 × sourceGiB` seconds (RMSE 9.070 s). The descriptive log-log exponent is 0.972; this does not establish asymptotically sublinear saving. Full-wall fitting produces an apparent exponent of 0.849 because it includes the fixed B pause.

The two-hour A run saved 370,930,688 logical population rows and 362,237 aligned world frames. Its full stop-to-saved observation was 1659.283–1659.595 s (about 27 min 40 s), including B. The primary nonpaused service bound was 1642.984–1644.614 s. The separate independent source/ZIP audit took 965.715 s and is excluded from saving time. Short handoff observation upper bounds across A stages were 0.392–0.454 s; these are conservative control brackets, not exact native stop latencies.

The immutable ordinary 0.5.26-dev player ran on an AC-powered M2 Pro (12 CPU/19 GPU cores, 32 GB), with 16 rigs × 64 locusts, 64 configured 128×128 face cameras, synthetic 120 Hz tracking for all rigs, full recording, HUD and ordinary telemetry. The native fullscreen was 3024×1898 at backing scale 2 despite the requested 1920×1080 window. No performance probe or experimental GC mode ran. This display scope is factual; it does not explain the later FPS change. Native recorded-frame rates were 59.234, 58.953, 48.931, 47.484, 49.766 and 50.310 FPS, so this is not a stable-60-FPS result. The coarse CPU/GPU and rolling-window FPS observations do not establish a cause or per-frame p99.

[Native validation and measurement scope](recording-scaling-native-validation-20261105.md), [native machine-readable receipt](recording-scaling-native-validation-20261105.json).

![Finalization scaling](recording-scaling-analysis-20261105.png)

[Standalone PNG](recording-scaling-analysis-20261105.png) · [Scalable SVG](recording-scaling-analysis-20261105.svg). Error bars show measurement bounds, not statistical confidence intervals. Minute labels identify the requested A stages; both plot axes and fits use their actual stored source sizes.


6 completed audited stages; 6 have the B event bounds needed for the primary fit. Primary time is A’s nonpaused service wall after bounded B-pause subtraction. Full observed wall and post-B-handoff remaining wall are separate comparisons. None is worker CPU time.

|Requested A min|Actual A min|Source GiB|Full save bounds s|Nonpaused service bounds s|Handoff control bounds s|Service s/GiB|Service s/million logical population rows|
|---:|---:|---:|---:|---:|---:|---:|---:|
|1.0|1.00|0.173|32.613–32.927|16.600–17.929|0.000–0.394|103.646|4.918|
|5.0|5.00|0.853|105.347–105.660|89.260–90.886|0.000–0.392|106.537|5.015|
|15.0|15.00|2.116|219.896–220.183|203.461–205.202|0.000–0.444|96.964|4.550|
|30.0|30.00|4.091|393.967–394.330|377.415–379.103|0.000–0.442|92.679|4.331|
|60.0|60.01|8.563|811.329–811.667|794.876–796.680|0.000–0.454|93.035|4.342|
|120.0|120.00|17.262|1659.283–1659.595|1642.984–1644.614|0.000–0.432|95.273|4.434|

The nonnegative model is `T = a + b × sourceGiB`. Here a = 0.297 s and b = 94.761 s/GiB; RMSE 9.070 s and R² 1.000.

The primary descriptive log-log exponent is 0.972 over this measured range (log-domain R² 1.000). A positive fixed cost can make this exponent below one while the underlying full scan remains Ω(bytes). This is not a claim of asymptotically sublinear validation.

|Fit basis|Fixed s|Slope s/GiB|RMSE s|Log-log exponent|
|---|---:|---:|---:|---:|
|observedFullSaveWall|15.274|94.763|8.993|0.849|
|nonpausedServiceWall|0.297|94.761|9.070|0.972|
|postBHandoffRemainingWall|0.000|94.672|9.152|0.984|

|Adjacent stages|Source byte ratio|Full wall ratio|Service wall ratio|Adjacent service exponent|
|---|---:|---:|---:|---:|
|1 → 2|4.932|3.209|5.069|1.017|
|2 → 3|2.481|2.084|2.258|0.896|
|3 → 4|1.933|1.791|1.847|0.931|
|4 → 5|2.093|2.058|2.101|1.005|
|5 → 6|2.016|2.045|2.064|1.034|


Actual evidence sizes and separate auditing:

|A stage min|Actual acquisition s|Source bytes|ZIP bytes|Logical population rows|World frames|Playable pose rows|Native recorded-frame rate|External audit s|
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|1|60.101|185,734,732|70,224,406|3,645,440|3,560|56,960|59.234|15.015|
|5|300.191|916,001,722|340,528,045|18,121,728|17,697|283,152|58.953|55.044|
|15|900.151|2,272,328,183|840,628,364|45,102,080|44,045|704,720|48.931|125.095|
|30|1800.190|4,392,153,079|1,610,531,320|87,532,544|85,481|1,367,696|47.484|230.169|
|60|3600.345|9,194,734,723|3,359,355,861|183,473,152|179,173|2,866,768|49.766|480.342|
|120|7200.054|18,535,097,794|6,725,061,373|370,930,688|362,237|5,795,792|50.310|965.715|

The ordinary telemetry CPU main/render/GPU summaries are retained in the JSON per stage. They are frame-weighted summaries of bounded telemetry windows; process CPU time includes multiple threads and is not the main-thread critical path. No live writer queue high-water mark or GC pause distribution was collected.

Limits:

- Full observed wall includes the fixed B witness. Primary service bounds subtract guaranteed pause [first live B telemetry observation,B stop request] and maximum pause [B start request,B handoff upper]. They are nonpaused wall, not worker CPU; source drain/control/other scheduling costs are not individually removed.
- Post-B-handoff remaining wall is also reported; pre-B work can already have processed part of A. The conservative pre-B opportunity upper includes all time from A stop request to first live B observation, not a measured work duration.
- Pause subtraction assumes the accepted driver stage proved A remained pending while B was live and paused heavy background work. The driver witness observations are retained; no concurrent worker-throughput measurement is inferred.
- Handoff is an externally bracketed control observation. Nominal 50 ms polling is not a hard latency guarantee; actual recorded bracket width is reported.
- preArchiveReceipt.pendingSecondsAtReceiptWrite ends before complete archive verification and is not substituted for full-save time.
- Source-folder bytes are stored bytes, potentially compressed. They are not decoded bytes traversed by CSV validation.
- Per-million-row normalization means logical population rows only; world and pose rows remain separate. No seed-only reconstruction or compact/full equivalence is inferred.
- A full source validation/archive pass has an Ω(bytes) lower bound. A finite-range log-log exponent below one does not establish asymptotically sublinear work; a fixed cost can cause the appearance.
- Single sequential stages provide no repeat-based confidence interval or causal thermal/GC attribution. Lower/upper sensitivity is measurement-bracket sensitivity only.
- Ordinary telemetry FPS values are rolling 0.5-second windows. No true per-frame p99, writer queue high-water mark, GC pause duration or physical presentation timing is derived here.
- Acquisition, handoff, full finalization, optional replay checks and external auditing are distinct timings. Each fit names its wall-time basis; external auditing is never included.

[Machine-readable analysis](recording-scaling-analysis-20261105.json). Input SHA-256: `e38d84ab453e7c25f121089f2f98ebe8c794b383846de9e8361684b84123aeff`.

Reproduce the core numeric analysis and plots from the frozen raw result using Python with Matplotlib installed (run after acquisition):

```sh
python3 -B tools/analyze_recording_scaling.py .local/recording-scaling-series-20261105/results.json --output-prefix /private/tmp/recording-scaling-reproduction
```

The matching JSON retains the input hash, measured-range fit residuals, lower-bound sensitivity, native measurement scope and plot review hashes. The explanatory opening and evidence-count table in this report were added after generation; the command reproduces the core fits and plotted data without changing the recordings.
