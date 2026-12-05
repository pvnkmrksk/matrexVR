using System.Collections.Generic;
using System.Linq;
using InSceneSequence;
using UnityEngine;

/// <summary>Standalone Swarm scene controller supporting wind/AGL flight motion and deferred baseline heading assessment.</summary>
public class SwarmController : MonoBehaviour, IInSceneSequencer
{
    public void InitializeScene(Dictionary<string, object> parameters)
    {
        KannadiConfig config = KannadiConfig.LoadSwarm(parameters);
        NightSkyController.Apply(gameObject, config.nightSky, config.skyboxPath, config.uniformSkyColor);
        LocustGround.Apply(gameObject.scene, config.groundAppearance);
        Keyboard.ApplyAutopilotConfig(config.autopilotEnabled, config.autopilotSpeed);

        bool phased = ExperimentPhases.IsPhase(parameters);
        bool holdForHeading = !phased && config.headingReference?.enabled == true && !config.headingReference.measureDuringPresentation;

        foreach (LocustSpawner spawner in FindObjectsOfType<LocustSpawner>())
        {
            if (!spawner.isActiveAndEnabled || spawner.gameObject.scene != gameObject.scene) continue;
            ClosedLoop rig = spawner.GetComponent<ClosedLoop>();
            int index = Kannadi.ParseVRIndex(spawner.name);
            VRConfig vr = config.vrConfigs?.FirstOrDefault(v => v.vrIndex == index);
            if (rig != null)
            {
                rig.SetLocustGains(vr?.closedLoopPosition ?? config.closedLoopPosition ?? 1,
                                  vr?.closedLoopOrientation ?? config.closedLoopOrientation ?? 1);
                var migration = rig.GetComponent<MigrationMotion>();
                if (migration == null && (config.windSpeed > 0 || config.aglHeight > 0))
                    migration = rig.gameObject.AddComponent<MigrationMotion>();
                if (migration != null)
                    migration.Configure(config.windSpeed, config.windDirection, config.aglHeight, config.groundLayerMask);

                Vector3 position = (vr?.initialPosition ?? config.initialPosition)?.ToVector3() ?? rig.transform.position;
                Vector3 rotation = (vr?.initialRotation ?? config.initialRotation)?.ToVector3() ?? rig.transform.eulerAngles;
                if (config.randomInitialRotation && config.resetRotationOnStart)
                    rotation.y = config.SampleInitialYaw(ExperimentRandom.InitialHeadingSample(config.initialHeadingSeed, index));
                if (vr != null || config.initialPosition != null || config.initialRotation != null || config.randomInitialRotation)
                    rig.ApplyStartPose(position, Quaternion.Euler(rotation), config.resetPositionOnStart, config.resetRotationOnStart);

                if (!phased)
                {
                    StimulusHeadingReference.For(rig).Begin(config.headingReference, reference =>
                    {
                        if (reference != null && config.SwarmEnabled && (config.useHeadingReference || holdForHeading))
                            SwarmConfiguration.Apply(spawner, config, rig);
                    });
                }
            }
            else if (config.headingReference?.enabled == true)
                throw new System.InvalidOperationException("Heading reference requires a ClosedLoop rig: " + spawner.name);

            if (config.SwarmEnabled && !holdForHeading)
                SwarmConfiguration.Apply(spawner, config, rig);
            else
                spawner.PrepareObservation();
        }
        SimpleOverheadCamera.EnsureInScene();
    }

    public void AdvanceStep(Dictionary<string, object> parameters) => InitializeScene(parameters);
    private void Start() => SimpleOverheadCamera.EnsureInScene();
}
