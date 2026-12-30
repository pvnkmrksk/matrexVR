# Recording scaling: work, observations and audit scope

Full validation/archive work is not expected to be asymptotically sublinear. Every accepted byte must be read and checked, and the ZIP must consume every source file. At fixed scene/model/camera settings, the useful starting model is `T = a + b × bytes`, with separate row counts and compression ratio. A positive fixed cost can make a finite-range log-log slope below one: for `T = a + bD`, the local slope is `bD / (a + bD)`, approaching one as duration grows. A lower seconds-per-minute value alone does not prove a different complexity class.

|Work|Relevant size|Expected behavior at fixed configuration|
|---|---|---|
|Native stop acknowledgement|Outstanding native take/encoder work|Independent of already-written VR rows; may include a bounded buffered tail or device delay|
|Owned VR writer drain|Pending frames/bytes at End|Depends on queue tail and service rate; steady queues keep it largely independent of historical duration|
|Compact mirror layout/config snapshots|Assets, rigs, resolved layouts|Mostly fixed per run/generation; amortizes over longer runs|
|Pose/population CSV inspection and SHA|Decoded rows/bytes plus stored file bytes|Linear full pass; compressed input adds decompression|
|World SHA/camera evidence|Frames × camera evidence|Linear in world bytes; 64 cameras remain present in each saved frame|
|Media copy/hash|Acknowledged source bytes|Linear data movement plus indexing/association work|
|ZIP|Source bytes, file count, entropy|At least linear input work; compression ratio/cache/storage can change observed throughput|
|Background waiting|Other queued jobs and active acquisition|Scheduling delay, not data processing CPU|

Camera-media association has an additional preexisting complication: each clip can scan its frame-log input and filter/sort that rig's pose anchors. Increasing clip/segment count may multiply that work. Do not extrapolate the no-video native scenario to camera-enabled recording without measuring it.

## Current instrumentation

Production exposes coarse job stages and a pending stopwatch, not a complete per-stage CPU trace. `Checking saved data` combines mandatory validation and summary inspection. The final source manifest's `finalizedUtc` and `pendingSecondsAtReceiptWrite` are written **before** ZIP completion. The stopwatch includes queue/acquisition pauses. Neither value is an archive-complete duration.

An ordinary immutable-player test can bracket these events externally:

1. Stop request/response and safe handoff observation.
2. Durable queue `ready` receipt: owned writers settled.
3. Finalized source manifest publication: inspection/media/metadata completed before ZIP.
4. Appearance of an owned `archive.zip.<id>.writing`, then final ZIP publication.
5. Durable queue `saved` receipt: full job completion bookkeeping.

Use a monotonic host clock and record actual polling brackets. File timestamps provide corroboration, not a monotonic clock. Keep full stop-to-saved wall, B-pause-adjusted service wall and post-B-handoff remaining wall separate. A save that finishes before the B handoff has zero remaining time; it is not an invalid primary observation. Source validation and summary cannot be separated exactly from these existing events without new instrumentation.

For every stage retain actual source and ZIP bytes, decoded population/pose/world rows, actual Unity frame range and duration, compression ratio, actual B witness bounds, handoff bounds, failure/receipt state and power/thermal/storage context. Fit the actual bytes/rows, not only requested duration. Six ascending single samples give descriptive scaling, not repeat-based confidence intervals; acquisition age, heat, cache residency and data entropy remain confounders. Report affine and log-log fits together and show interval sensitivity. Do not identify GC pauses from completed collection counts alone.

## Independent streaming auditor

`tools/test_recording_scaling_audit.py` builds a source-fingerprinted .NET BCL helper outside `Assets`. Prepare it before capture:

```sh
python3 -B tools/test_recording_scaling_audit.py --prepare-only
```

After both jobs are saved and the native timing window is idle:

```sh
python3 -B tools/test_recording_scaling_audit.py \
  --recording /absolute/run-A --recording /absolute/run-B \
  --rigs 16 --agents 64 --report /outside/recordings/audit.json
```

It checks the fixed-scene, full private-Swarm scenario: saved-job checksum/state, finalized manifest and accepted/written receipts, every contiguous world/pose/population frame, per-frame complete agent membership, valid captured timestamps, pose monotonic clocks, finite numeric poses/unit quaternions, all 64 camera identities and array shapes, every world-frame SHA, all source-file SHA values and every ZIP entry against its source in 64 KiB blocks. Source/ZIP hashes and metadata must also match before and after inspection.

CSV fields that are not needed for alignment, including animation JSON, are parsed for CSV grammar and size without creating discarded strings. Their complete raw source/ZIP bytes and manifest hashes are still checked. This audit does not claim to restore or render every animation; rendered replay is a separate gate. It supports canonical pose object names such as `VR14 Kannadi`. World `unityTime` is the **scaled** `Time.timeAsDouble`: equal values on distinct Unity frames are valid. The audit requires finite nondecreasing scaled time, reports flat transitions/max run, and separately enforces unique contiguous Unity frame IDs and strictly increasing pose `monotonicTime`.

Memory is bounded by a row/field cap, per-frame membership, fixed-size buffers and file inventory—not acquisition frames or agent-row count. There is no all-frame list or exact speed-median sort. Independent audit wall time is reported separately and must not be included in native finalization timing. The focused corruption suite and actual ordinary-player smoke are recorded separately from the duration series.

## Long-run boundaries to observe

- Normal acquisition queues are bounded; rising backlog, drops or failure invalidates the run. Duration alone should not increase retained writer buffers when service remains steady.
- The preexisting camera-association cap is two million anchors **across the session**. At 16 rigs with one applied input per 60 Hz rendered pose, that is about 34.7 minutes. It warns and stops adding video associations, not VR pose/population data. No-video sessions do not collect those anchors. Successful jobs release anchor references/backing capacity after durable completion.
- Fresh full replay loads pose samples into memory; that is a separate duration-dependent cost from streaming finalization and auditing.
- Source folders plus completed ZIPs remain retained; estimate free space from observed bytes/second and archive ratio, including all earlier stages and a temporary ZIP. A run exceeding RAM can change cache/writeback behavior even with linear algorithms.
- Interruption must target only owned processes. A saved/durably ready sealed job can resume under its creating build and OS lease. An unfinished live run remains explicitly incomplete; it must not be promoted merely because some rows survived.

These are interpretation and test-method boundaries, not evidence of a new runtime defect or a guarantee about untested duration/hardware.
