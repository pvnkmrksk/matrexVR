#!/usr/bin/env python3
"""Check mirrored walking direction, immobility, turnover, and stale input in the barrage scorer."""
import math

from build_swarm_barrage import make_schedule
from score_swarm_barrage import collect, programmed_counts, tables
from validate_swarm_barrage_recording import checkpoint_nodes


def observations(assignments):
    frame = 0
    for pid, row in assignments.items():
        sign = 1 if row["reference_side"] == "right" else -1
        x = z = 0.
        for sample in range(60 * 8 + 1):
            t = sample / 8
            if sample:
                dx = 2 if row["condition"] == "equal_near" else 0
                if row["condition"] == "persistent" and t > 31:
                    dx = 1
                x += sign * dx / 8
                z += 1 / 8
            for rig in ("VR1", "VR2", "VR3"):
                active = rig != "VR2"
                lost = rig == "VR3" and row["reference_side"] == "right" and row["condition"] == "equal_near"
                record = dict(sequenceTitle=row["sequence_title"], ConfigFile=row["config_file"],
                              monotonicTime=str(frame/8), trackerReceiverSessionId="fixture",
                              trackerInputEpoch="1", trackerReceiveSequence="1" if lost else str(frame+1),
                              trackingMode="WalkingDelta", trackerAppliedThisFrame="True",
                              GameObjectPosX=str(x if active else 0), GameObjectPosZ=str(z if active else 0),
                              GameObjectRotY=str(90*sign if active else 0))
                yield pid, rig, frame, t, record
            frame += 1


def main():
    model = dict(groups=[dict(slots=[0, 20], changeTimes=[4, 8]), dict(slots=[1, 21], changeTimes=[5, 9])],
                 states=["DD"+"D"*18+"GG"+"D"*10, "GG"+"D"*30, "DD"+"D"*18+"GG"+"D"*10])
    assert programmed_counts(model, 3.9) == (2, 0, 2)
    assert programmed_counts(model, 4.) == (2, 1, 1)
    assert programmed_counts(model, 5.) == (2, 2, 0)
    assert programmed_counts(model, 9.) == (2, 0, 2)
    renderer = [{"enabled": True, "materials": []}]
    target = dict(rendererTable=[[], renderer], nodes=[dict(path="", renderers=[]),
                    dict(path="0", rendererRef=0), dict(path="0/0", rendererRef=1)])
    assert checkpoint_nodes(target)["0/0"]["renderers"] == renderer
    try:
        checkpoint_nodes(dict(rendererTable=[renderer], nodes=[dict(path="", rendererRef=-1)]))
    except ValueError:
        pass
    else:
        raise AssertionError("Invalid renderer reference passed")
    manifest = [{k: str(v) for k,v in row.items()} for row in make_schedule(1601)]
    assigned = {row["trial"]: row for row in manifest}
    subjects = {f"VR{i}": f"animal{i}" for i in range(1,4)}
    windows, bins = collect(observations(assigned), assigned, subjects, .25)
    trials, _, animals, temporal = tables(manifest, subjects, windows, bins, .9)
    walker, still, missing = animals
    assert walker["equal_count_near_greg_velocity_cm_s"] == 2
    assert walker["equal_count_near_greg_heading"] == 1
    assert walker["persistent_minus_churn_after_first_delta_velocity_cm_s"] == 1
    assert still["equal_count_near_greg_velocity_cm_s"] == 0
    assert still["primary_mirrors_valid"] == 2
    assert missing["equal_count_near_greg_velocity_cm_s"] is None
    assert missing["primary_mirrors_valid"] == 1
    for row in trials:
        if row["rig"] == "VR1" and row["condition"] == "greg_dot":
            # Fixture walks +Z on both trials. Reversing the carrier must
            # reverse its sign even when the reference side is unchanged.
            expected = 1. if row["carrier_sign"] == "+" else -1.
            assert row["whole_carrier_velocity_cm_s"] == expected
        if row["condition"] == "equal_near" and row["rig"] == "VR1":
            assert row["whole_valid_s"] == 52
            assert row["whole_signed_dx_cm"] == 104
            assert math.isclose(row["whole_direction_fraction"], 2/math.sqrt(5))
        if row["rig"] == "VR2":
            assert row["whole_direction_fraction"] is None and row["whole_path_cm"] == 0
    values = [r for r in temporal if r["condition"] == "persistent" and r["rig"] == "VR1"]
    assert values[30]["signed_velocity_cm_s"] == 0 and values[31]["signed_velocity_cm_s"] == 1
    print("Passed walking direction, mirror pairing, stationary inclusion, packet loss and turnover cases")


if __name__ == "__main__":
    main()
