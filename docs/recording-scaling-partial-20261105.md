# Recording finalization scaling — partial, 3 of 6

This provisional report uses only the first three independently accepted stages. Stage 4 was under audit when this snapshot was analyzed; later stages are excluded. No final scaling conclusion is claimed. No plots were generated during the native series.

3 completed audited stages; 3 have the B event bounds needed for the primary fit. Primary time is A’s nonpaused service wall after bounded B-pause subtraction. Full observed wall and post-B-handoff remaining wall are separate comparisons. None is worker CPU time.

|Requested A min|Actual A min|Source GiB|Full save bounds s|Nonpaused service bounds s|Handoff control bounds s|Service s/GiB|Service s/million logical population rows|
|---:|---:|---:|---:|---:|---:|---:|---:|
|1.0|1.00|0.173|32.613–32.927|16.600–17.929|0.000–0.394|103.646|4.918|
|5.0|5.00|0.853|105.347–105.660|89.260–90.886|0.000–0.392|106.537|5.015|
|15.0|15.00|2.116|219.896–220.183|203.461–205.202|0.000–0.444|96.964|4.550|

The nonnegative model is `T = a + b × sourceGiB`. Here a = 4.507 s and b = 95.628 s/GiB; RMSE 3.444 s and R² 0.998.

The primary descriptive log-log exponent is 0.978 over this measured range (log-domain R² 0.999). A positive fixed cost can make this exponent below one while the underlying full scan remains Ω(bytes). This is not a claim of asymptotically sublinear validation.

|Fit basis|Fixed s|Slope s/GiB|RMSE s|Log-log exponent|
|---|---:|---:|---:|---:|
|observedFullSaveWall|19.411|95.641|3.343|0.756|
|nonpausedServiceWall|4.507|95.628|3.444|0.978|
|postBHandoffRemainingWall|3.451|95.453|3.389|1.000|

|Adjacent stages|Source byte ratio|Full wall ratio|Service wall ratio|Adjacent service exponent|
|---|---:|---:|---:|---:|
|1 → 2|4.932|3.209|5.069|1.017|
|2 → 3|2.481|2.084|2.258|0.896|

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

Excluded/incomplete stages:

- Stage 3: Stage has no affirmative passed flag after A/B data audits.

[Machine-readable analysis](recording-scaling-partial-20261105.json). Input SHA-256: `d64309e552bcd1b133196e852a45f37b53585e2783a39db4f45cae434e5cf574`.
