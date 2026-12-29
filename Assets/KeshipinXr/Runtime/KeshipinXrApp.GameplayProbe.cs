#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace KeshipinXr
{
    public sealed partial class KeshipinXrApp
    {
        struct Trial
        {
            public Vector3 Shooter;
            public Vector3 Target;
            public float TargetTravel;
            public float PeakTargetSpeed;
            public float TargetTurn;
            public float Seconds;
            public bool ShooterOff;
            public bool TargetOff;
        }

        public void EditorRunGameplay(Action<bool> done)
        {
            StartCoroutine(VerifyGameplay(done));
        }

        IEnumerator VerifyGameplay(Action<bool> done)
        {
            Directory.CreateDirectory(ProbeFolder);
            File.WriteAllText(ProbeFolder + "/report.txt", "");
            probeTarget = new RenderTexture(1280, 720, 24);
            viewCamera.targetTexture = probeTarget;
            hands.Probe = new HandPoseReader.ProbeInput();
            settings.ShotStrength = 1f;
            settings.TurnSeconds = 20f;
            settings.ReduceEffects = false;
            settings.ReduceFlash = false;
            settings.Japanese = true;
            EditorBeginMatch();
            yield return Settle();

            yield return VerifyPull();
            yield return VerifyLiveHit();
            Capture("24-cpu-turn");

            BeginManualPhysics();
            VerifySlides();
            VerifyHits();
            Physics.simulationMode = SimulationMode.FixedUpdate;

            File.AppendAllText(ProbeFolder + "/report.txt", "failures=" + probeFailures + "\n");
            done(probeFailures == 0);
        }

        IEnumerator VerifyPull()
        {
            var frame = boardLock.Frame;
            Capture("20-player-turn");
            settings.ShotStrength = 0.8f;
            var rest = frame.ToLocal(erasers[0].transform.position);
            var drift = 0f;
            hands.Probe.Point = erasers[0].transform.position;
            hands.Probe.Held = true;
            yield return null;
            yield return null;
            var grabbed = pinch.Busy;
            for (var i = 1; i <= 12; i++)
            {
                hands.Probe.Point = frame.ToWorld(rest + new Vector3(-0.005f, 0f, -0.002f) * i);
                yield return new WaitForFixedUpdate();
                yield return null;
                drift = Mathf.Max(drift, Vector3.Distance(rest, frame.ToLocal(erasers[0].transform.position)));
            }

            Check("eraser stays put while pulled (drift " + (drift * 1000f).ToString("F1") + " mm)", grabbed && drift < 0.001f && !erasers[0].Fallen);
            Capture("21-pull-preview");
            var predicted = aimArrow.Travel;
            hands.Probe.Point = frame.ToWorld(rest + new Vector3(0.05f, 0f, -0.05f));
            hands.Probe.Held = false;
            yield return null;
            yield return null;
            Check("releasing the pull fires", phase == MatchPhase.Simulating && !AllSettled() && !aimArrow.Visible);
            yield return new WaitForSeconds(0.1f);
            Capture("22-flight");
            var settledEarly = false;
            var limit = Time.time + 5f;
            while (phase == MatchPhase.Simulating && Time.time < limit)
            {
                settledEarly = !erasers[0].Resting(frame) || !erasers[1].Resting(frame);
                yield return null;
            }

            var moved = frame.ToLocal(erasers[0].transform.position) - rest;
            moved.y = 0f;
            var angle = Vector3.Angle(moved, new Vector3(0.005f, 0f, 0.002f));
            Check("released eraser goes " + Cm(moved.magnitude) + " opposite the pull (" + angle.ToString("F1") + " deg off), preview said " + Cm(predicted), angle < 1f && Mathf.Abs(moved.magnitude / predicted - 1f) < 0.05f);
            Check("the turn waits until slide and spin end", !settledEarly && phase == MatchPhase.CpuTurn);
            settings.ShotStrength = 1f;

            cpu.Cancel();
            PlaceErasers();
            BeginPlayer();
            hands.Probe.Point = erasers[0].transform.position;
            yield return null;
            hands.Probe.Held = true;
            yield return null;
            hands.Probe.Point -= frame.Forward * 0.08f;
            yield return null;
            var pulling = pinch.Busy && aimArrow.Visible;
            turnTimer = 0f;
            yield return null;
            Check("a timeout cancels the pull", pulling && phase == MatchPhase.CpuTurn && !pinch.Busy);
            cpu.Cancel();
            BeginPlayer();
            hands.Probe.Point = erasers[0].transform.position;
            yield return null;
            yield return null;
            Check("a hand still closed from last turn does not grab", !pinch.Busy && !aimArrow.Visible);
            hands.Probe.Held = false;
            yield return null;
        }

        IEnumerator VerifyLiveHit()
        {
            PoseEraser(0, new Vector3(-0.08f, 0f, -0.05f));
            PoseEraser(1, new Vector3(-0.06f, 0f, 0.03f), 25f);
            probeTargetHit = null;
            Fire(new ShotCommand { LocalDirection = Vector3.forward, Power01 = 0.7f, EraserIndex = 0 });
            var limit = Time.time + 5f;
            while (!probeTargetHit.HasValue && Time.time < limit)
            {
                yield return null;
            }

            yield return new WaitForSeconds(0.08f);
            Capture("23-after-hit");
            while (phase == MatchPhase.Simulating && Time.time < limit)
            {
                yield return null;
            }

            Check("the CPU turn follows the hit", phase == MatchPhase.CpuTurn);
            yield return null;
        }

        void VerifySlides()
        {
            var parked = new Vector3(0.27f, 0f, -0.17f);
            foreach (var power in new[] { 0.3f, 0.5f, 0.8f, 1f })
            {
                var slide = RunTrial(new Vector3(-0.27f, 0f, 0.05f), parked, Vector3.right, power);
                var measured = slide.Shooter.x + 0.27f;
                var predicted = ShotPhysics.DistanceForPower(power);
                Check("free slide at " + power.ToString("P0") + ": " + Cm(measured) + " in " + slide.Seconds.ToString("F2") + " s, predicted " + Cm(predicted), Mathf.Abs(measured / predicted - 1f) < 0.05f && !slide.ShooterOff);
            }

            Check("full power slides 45-50 cm", ShotPhysics.MaxSlide >= 0.45f && ShotPhysics.MaxSlide <= 0.50f);
            Check("power and distance round-trip", Mathf.Approximately(ShotPhysics.PowerForDistance(ShotPhysics.DistanceFor(ShotPhysics.SpeedFor(ShotPhysics.DistanceForPower(0.6f)))), 0.6f));

            ice.AddPatch(new Vector3(-0.12f, 0f, 0.05f));
            var icy = RunTrial(new Vector3(-0.27f, 0f, 0.05f), parked, Vector3.right, 0.5f);
            ice.Clear();
            Check("half power across ice goes " + Cm(icy.Shooter.x + 0.27f), icy.Shooter.x + 0.27f > ShotPhysics.DistanceForPower(0.5f) + 0.06f);

            foreach (ObstacleKind kind in Enum.GetValues(typeof(ObstacleKind)))
            {
                var wall = AddObstacle(kind, Vector3.zero);
                wall.transform.rotation = boardLock.Frame.Rotation * Quaternion.Euler(0f, 90f, 0f);
                var bounce = RunTrial(new Vector3(-0.15f, 0f, 0f), parked, Vector3.right, 1f);
                Check(kind + " stops a full-power eraser at x " + Cm(bounce.Shooter.x) + " y " + Cm(bounce.Shooter.y), bounce.Shooter.x < -0.03f && Mathf.Abs(bounce.Shooter.y - XrEraser.Height * 0.5f) < 0.002f);
                RemoveObstaclesNow();
            }
        }

        void VerifyHits()
        {
            var hit = RunTrial(new Vector3(-0.22f, 0f, 0f), new Vector3(-0.12f, 0f, 0f), Vector3.right, 0.8f);
            Check("80% hit from 10 cm: " + Describe(hit) + ", striker stops " + Cm(hit.Shooter.x + 0.12f + XrEraser.Length) + " after contact", hit.TargetTravel >= 0.18f && !hit.TargetOff);
            hit = RunTrial(new Vector3(-0.22f, 0f, 0f), new Vector3(-0.12f, 0f, 0.012f), Vector3.right, 0.8f);
            Check("off-centre end hit: " + Describe(hit) + ", striker drifts " + Cm(hit.Shooter.z), hit.TargetTurn >= 60f);
            hit = RunTrial(new Vector3(0f, 0f, -0.05f), new Vector3(0.02f, 0f, 0.03f), Vector3.forward, 0.5f);
            Check("off-centre side hit: " + Describe(hit) + ", striker drifts " + Cm(hit.Shooter.x), hit.TargetTurn >= 60f && hit.Shooter.x < -0.01f);
            hit = RunTrial(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.03f), Vector3.forward, 0.5f, 40f);
            Check("hit on a turned eraser: " + Describe(hit) + ", striker drifts " + Cm(hit.Shooter.x), hit.TargetTurn >= 60f);
            hit = RunTrial(new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.12f), Vector3.forward, 1f);
            Check("opening full-power hit: " + Describe(hit), !hit.TargetOff && !hit.ShooterOff && hit.TargetTravel >= 0.03f && hit.TargetTravel <= 0.07f);
            hit = RunTrial(new Vector3(0f, 0f, -0.06f), new Vector3(0f, 0f, 0.12f), Vector3.forward, 1f);
            Check("full-power hit from 18 cm with 8 cm behind: " + Describe(hit), hit.TargetOff);
            for (var gap = 0.24f; gap > 0.16f; gap -= 0.01f)
            {
                hit = RunTrial(new Vector3(0f, 0f, 0.12f - gap), new Vector3(0f, 0f, 0.12f), Vector3.forward, 1f);
                Note("centre distance " + Cm(gap) + ": " + Describe(hit));
            }

            hit = RunTrial(new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 0.072f), Vector3.forward, 1f);
            for (var i = 0; i < 200; i++)
            {
                StepPhysics();
            }

            var fallen = boardLock.Frame.ToLocal(erasers[1].Body.position);
            var tilt = Vector3.Angle(erasers[1].Body.rotation * Vector3.up, boardLock.Frame.Up);
            Check("knocked eraser falls and tumbles: height " + Cm(fallen.y) + " tilt " + tilt.ToString("F0") + " deg", hit.TargetOff && fallen.y < -0.1f);
        }

        static string Describe(Trial hit)
        {
            return "target speed " + hit.PeakTargetSpeed.ToString("F2") + " m/s, travel " + Cm(hit.TargetTravel) + ", turn " + hit.TargetTurn.ToString("F0") + " deg" + (hit.TargetOff ? " (off)" : "");
        }

        void BeginManualPhysics()
        {
            Physics.simulationMode = SimulationMode.Script;
            feedback.DisableFlash = feedback.DisableParticles = feedback.DisableHitstop = feedback.DisableAudio = true;
            phase = MatchPhase.PlaceObstacles;
        }

        void PoseEraser(int index, Vector3 local, float yaw = 0f)
        {
            var frame = boardLock.Frame;
            erasers[index].ResetPose(frame.ToWorld(new Vector3(local.x, XrEraser.Height * 0.5f, local.z)), frame.Rotation * Quaternion.Euler(0f, yaw, 0f));
        }

        Trial RunTrial(Vector3 shooter, Vector3 target, Vector3 direction, float power, float targetYaw = 0f, int index = 0, float shooterYaw = 0f)
        {
            var frame = boardLock.Frame;
            var a = erasers[index];
            var b = erasers[1 - index];
            PoseEraser(index, shooter, shooterYaw);
            PoseEraser(1 - index, target, targetYaw);
            Physics.SyncTransforms();
            for (var i = 0; i < 4; i++)
            {
                StepPhysics();
            }

            var start = frame.ToLocal(b.Body.position);
            var trial = new Trial();
            a.Launch(new ShotCommand { LocalDirection = direction, Power01 = power, EraserIndex = index }, frame);
            for (var i = 0; i < 800; i++)
            {
                StepPhysics();
                trial.Seconds += Time.fixedDeltaTime;
                trial.Shooter = frame.ToLocal(a.Body.position);
                trial.Target = frame.ToLocal(b.Body.position);
                trial.ShooterOff |= !frame.ContainsLocal(trial.Shooter);
                trial.TargetOff |= !frame.ContainsLocal(trial.Target);
                trial.PeakTargetSpeed = Mathf.Max(trial.PeakTargetSpeed, b.Body.linearVelocity.magnitude);
                trial.TargetTurn += Mathf.Abs(b.MotionOn(frame).Spin) * Time.fixedDeltaTime * Mathf.Rad2Deg;
                if (trial.TargetOff || trial.ShooterOff || (a.Resting(frame) && b.Resting(frame)))
                {
                    break;
                }
            }

            var moved = trial.Target - start;
            moved.y = 0f;
            trial.TargetTravel = moved.magnitude;
            return trial;
        }

        void RemoveObstaclesNow()
        {
            foreach (var obstacle in obstacles)
            {
                obstacle.gameObject.SetActive(false);
            }

            ClearObstacles();
        }

        void StepPhysics()
        {
            StepErasers(Time.fixedDeltaTime);
            Physics.Simulate(Time.fixedDeltaTime);
        }

        static string Cm(float metres)
        {
            return (metres * 100f).ToString("F1") + " cm";
        }

        static void Note(string text)
        {
            File.AppendAllText(ProbeFolder + "/report.txt", "     " + text + "\n");
        }
    }
}
#endif
