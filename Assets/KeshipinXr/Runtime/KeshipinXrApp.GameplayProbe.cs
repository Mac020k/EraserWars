#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
            Check("the CPU HUD uses its accent and counts down: " + hudText.text, hudText.color == TurnStyle.Accent(1) && hudText.text.Contains("秒"));
            viewCamera.backgroundColor = new Color(0.72f, 0.53f, 0.34f);
            Capture("24b-cpu-turn-wood");
            viewCamera.backgroundColor = Color.black;

            BeginManualPhysics();
            VerifySlides();
            VerifyHits();
            VerifyPlanInputs();
            VerifyCpuShots();
            NoteMatches();
            VerifyBlockedCpu();
            Physics.simulationMode = SimulationMode.FixedUpdate;

            File.AppendAllText(ProbeFolder + "/report.txt", "failures=" + probeFailures + "\n");
            done(probeFailures == 0);
        }

        IEnumerator VerifyPull()
        {
            var frame = boardLock.Frame;
            yield return null;
            Capture("20-player-turn");
            Check("the player HUD uses the player accent", hudText.color == TurnStyle.Accent(0) && hudText.text.Contains("秒"));
            viewCamera.backgroundColor = new Color(0.72f, 0.53f, 0.34f);
            Capture("20b-player-turn-wood");
            viewCamera.backgroundColor = Color.black;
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
            Check("the launch stretches the visual " + erasers[0].Visual.localScale.ToString("F2"), erasers[0].Visual.localScale.x > 1.05f);
            Check("releasing the pull fires", phase == MatchPhase.Simulating && !AllSettled() && !aimArrow.Visible);
            yield return new WaitForSeconds(0.1f);
            Capture("22-flight");
            Check("the HUD keeps the shooter's color in flight", hudText.color == TurnStyle.Accent(0));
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
            var frame = boardLock.Frame;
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
            Check("the struck visual hops " + (erasers[1].Visual.localPosition.y * 1000f).ToString("F1") + " mm while its body stays down", erasers[1].Visual.localPosition.y > 0.002f && Mathf.Abs(frame.ToLocal(erasers[1].Body.position).y - XrEraser.Height * 0.5f) < 0.001f);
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

        void VerifyPlanInputs()
        {
            const float room = 0.05f;
            const float transfer = 0.5f;
            var near = CpuShotPlan.For(0.05f, room, transfer, 1f);
            var far = CpuShotPlan.For(0.15f, room, transfer, 1f);
            var deep = CpuShotPlan.For(0.05f, 0.12f, transfer, 1f);
            var unreachable = CpuShotPlan.For(0.05f, 0.4f, transfer, 1f);
            Note("max power near " + near.MaxDistance.ToString("F3") + ", longer gap " + far.MaxDistance.ToString("F3") + ", more edge room " + deep.MaxDistance.ToString("F3") + ", unreachable " + unreachable.MaxDistance.ToString("F3"));
            Check("a longer gap raises max power", near.CanKnockOff && far.CanKnockOff && far.MaxDistance > near.MaxDistance);
            Check("more edge room raises max power", deep.CanKnockOff && deep.MaxDistance > near.MaxDistance);
            Check("an unreachable knock-off uses the strongest push", !unreachable.CanKnockOff && Mathf.Approximately(unreachable.MaxDistance, ShotPhysics.MaxSlide));
            Check("max power leaves a margin over the predicted knock-off", near.MaxDistance > near.KnockOffDistance && near.MinDistance < near.KnockOffDistance);

            PoseEraser(0, new Vector3(0.05f, 0f, -0.08f));
            PoseEraser(1, new Vector3(0.02f, 0f, 0.06f), 20f);
            Physics.SyncTransforms();
            var plan = PlanCpu();
            var draws = new List<float>();
            for (var i = 0; i < 40; i++)
            {
                cpu.BeginTurn(erasers[1], erasers[0], obstacles, ice, boardLock.Frame);
                draws.Add(ShotPhysics.DistanceForPower(cpu.Shot.Power01));
            }

            cpu.Cancel();
            var low = Mathf.Min(draws.ToArray());
            var high = Mathf.Max(draws.ToArray());
            Check("40 draws span " + Cm(low) + " to " + Cm(high) + " inside " + Cm(plan.MinDistance) + " to " + Cm(plan.MaxDistance), low >= plan.MinDistance - 0.0001f && high <= plan.MaxDistance + 0.0001f && high - low > (plan.MaxDistance - plan.MinDistance) * 0.5f);
        }

        CpuShotPlan PlanCpu()
        {
            var frame = boardLock.Frame;
            return CpuShotPlan.Choose(erasers[1].FootprintOn(frame), erasers[0].FootprintOn(frame), obstacles.ConvertAll(o => o.FootprintOn(frame)), ice);
        }

        void VerifyCpuShots()
        {
            const int situations = 2000;
            var random = new System.Random(7);
            float Range(float half) => (float)(random.NextDouble() * 2.0 - 1.0) * half;
            var reachable = 0;
            var atMax = 0;
            var drawn = 0;
            var selfFalls = 0;
            var easy = new Vector2Int();
            var hard = new Vector2Int();
            for (var i = 0; i < situations; i++)
            {
                var cpuAt = new Vector3(Range(0.27f), 0f, Range(0.17f));
                var playerAt = new Vector3(Range(0.27f), 0f, Range(0.17f));
                var cpuYaw = Range(180f);
                var playerYaw = Range(180f);
                if (Vector3.Distance(cpuAt, playerAt) < 0.05f)
                {
                    continue;
                }

                PoseEraser(1, cpuAt, cpuYaw);
                PoseEraser(0, playerAt, playerYaw);
                Physics.SyncTransforms();
                var plan = PlanCpu();
                var direction = new Vector3(plan.Direction.x, 0f, plan.Direction.y);
                var power = Mathf.Lerp(plan.MinDistance, plan.MaxDistance, (float)random.NextDouble());
                var shot = RunTrial(cpuAt, playerAt, direction, ShotPhysics.PowerForDistance(power), playerYaw, 1, cpuYaw);
                selfFalls += shot.ShooterOff && !shot.TargetOff ? 1 : 0;
                if (!plan.CanKnockOff)
                {
                    drawn += shot.TargetOff ? 1 : 0;
                    continue;
                }

                reachable++;
                atMax += RunTrial(cpuAt, playerAt, direction, ShotPhysics.PowerForDistance(plan.MaxDistance), playerYaw, 1, cpuYaw).TargetOff ? 1 : 0;
                var off = shot.TargetOff ? 1 : 0;
                if (plan.MaxDistance < 0.2f)
                {
                    easy += new Vector2Int(off, 1);
                }
                else
                {
                    hard += new Vector2Int(off, 1);
                }
            }

            var hits = easy.x + hard.x;
            Check("max power knocks off in " + Rate(atMax, reachable) + " of reachable situations", atMax >= reachable * 0.9f);
            Check("drawn power knocks off in " + Rate(hits, reachable), hits >= reachable * 0.3f && hits <= reachable * 0.4f);
            Check("short and near-edge shots knock off more: " + Rate(easy.x, easy.y) + " against " + Rate(hard.x, hard.y), easy.x * hard.y > hard.x * easy.y);
            Check("CPU falls by itself in " + Rate(selfFalls, situations), selfFalls <= situations * 0.01f);
            Note("unreachable situations knocked off anyway: " + drawn + ", all situations " + Rate(hits + drawn, situations));
        }

        void NoteMatches()
        {
            var random = new System.Random(11);
            var shots = 0;
            var knockOffs = 0;
            var selfFalls = 0;
            var playerKnockOffs = 0;
            var playerShots = 0;
            for (var match = 0; match < 60; match++)
            {
                var at = new[] { new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.12f) };
                var yaw = new float[2];
                for (var turn = 0; turn < 24; turn++)
                {
                    var side = turn % 2;
                    PoseEraser(0, at[0], yaw[0]);
                    PoseEraser(1, at[1], yaw[1]);
                    Physics.SyncTransforms();
                    Vector3 direction;
                    float power;
                    if (side == 0)
                    {
                        direction = Quaternion.Euler(0f, (float)(random.NextDouble() * 12.0 - 6.0), 0f) * (at[1] - at[0]).normalized;
                        power = 0.4f + 0.6f * (float)random.NextDouble();
                        playerShots++;
                    }
                    else
                    {
                        var plan = PlanCpu();
                        direction = new Vector3(plan.Direction.x, 0f, plan.Direction.y);
                        power = ShotPhysics.PowerForDistance(Mathf.Lerp(plan.MinDistance, plan.MaxDistance, (float)random.NextDouble()));
                        shots++;
                    }

                    var trial = RunTrial(at[side], at[1 - side], direction, power, yaw[1 - side], side, yaw[side]);
                    if (trial.TargetOff || trial.ShooterOff)
                    {
                        knockOffs += side == 1 && trial.TargetOff ? 1 : 0;
                        selfFalls += side == 1 && !trial.TargetOff ? 1 : 0;
                        playerKnockOffs += side == 0 && trial.TargetOff ? 1 : 0;
                        break;
                    }

                    for (var i = 0; i < 2; i++)
                    {
                        at[i] = boardLock.Frame.ToLocal(erasers[i].Body.position);
                        at[i].y = 0f;
                        yaw[i] = erasers[i].FootprintOn(boardLock.Frame).Yaw * Mathf.Rad2Deg;
                    }
                }
            }

            Note("60 simulated matches: CPU knock-offs per shot " + Rate(knockOffs, shots) + ", CPU self-falls " + selfFalls + ", player with 6 deg aim error " + Rate(playerKnockOffs, playerShots));
        }

        void VerifyBlockedCpu()
        {
            AddObstacle(ObstacleKind.Cup, new Vector3(0f, 0f, 0.02f));
            Physics.SyncTransforms();
            var cpuAt = new Vector3(0f, 0f, 0.12f);
            var playerAt = new Vector3(0.01f, 0f, -0.12f);
            PoseEraser(1, cpuAt);
            PoseEraser(0, playerAt);
            Physics.SyncTransforms();
            var plan = PlanCpu();
            var straight = new Vector2(playerAt.x - cpuAt.x, playerAt.z - cpuAt.z);
            var shot = RunTrial(cpuAt, playerAt, new Vector3(plan.Direction.x, 0f, plan.Direction.y), ShotPhysics.PowerForDistance(plan.MaxDistance), 0f, 1);
            Check("a cup in the way turns the CPU aim " + Vector2.Angle(straight, plan.Direction).ToString("F0") + " deg and it stays on the board", Vector2.Angle(straight, plan.Direction) > 3f && !shot.ShooterOff);
            RemoveObstaclesNow();
        }

        static string Rate(int count, int total)
        {
            return (100f * count / Mathf.Max(1, total)).ToString("F0") + "% (" + count + "/" + total + ")";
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
