// 추가: 조리 미니게임의 공통 동작과 계량, 섞기, 타이밍, 배치, 성형 구현.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge.CookingExam
{
    public abstract class CookingMiniGameBase
    {
        public static CookingMiniGameBase Create(GameRow row, CookingStageView view) => row.Kind switch
        {
            GameKind.Measuring => new MeasuringMiniGame(row, view),
            GameKind.Mixing => new MixingMiniGame(row, view),
            GameKind.Timing => new TimingMiniGame(row, view),
            GameKind.Shaping => new ShapingMiniGame(row, view),
            GameKind.Placement => new PlacementMiniGame(row, view),
            _ => throw new ArgumentException(row.miniGameType)
        };

        protected readonly GameRow Row;
        protected readonly CookingStageView View;
        protected float Value;
        protected bool Held;
        public bool Done { get; protected set; }
        public float TimeUsed { get; private set; }
        public virtual float Progress => Value / Row.targetValue;
        public virtual string Readout => $"{Value:0.00}";
        public virtual bool InRange => Mathf.Abs(Value - Row.targetValue) <= Row.tolerance;
        public virtual float Quality => CookingScoreCalculator.Accuracy(Value - Row.targetValue, Row.tolerance);

        protected CookingMiniGameBase(GameRow row, CookingStageView view)
        {
            Row = row;
            View = view;
        }

        public void Tick(float seconds)
        {
            if (Done) return;
            float dt = Mathf.Min(seconds, Row.duration - TimeUsed);
            TimeUsed += dt;
            Advance(dt);
            if (TimeUsed >= Row.duration)
            {
                Cancel();
                Done = true;
            }
        }

        protected virtual void Advance(float dt) { }
        public virtual void Down(Vector2 p, bool tool) { }
        public virtual void Drag(Vector2 p) { }
        public virtual void Up(Vector2 p) => Held = false;
        public virtual void Cancel() => Held = false;
        public virtual void Finish() => Done = true;
    }

    public sealed class MeasuringMiniGame : CookingMiniGameBase
    {
        private bool _released;
        public override float Quality => _released ? base.Quality : 0;
        public MeasuringMiniGame(GameRow row, CookingStageView view) : base(row, view) => view.Pour(0, false);
        public override void Down(Vector2 p, bool tool) => Held = tool;
        protected override void Advance(float dt)
        {
            if (Held) Value += Row.inputRate * dt;
            View.Pour(Progress, Held);
        }
        public override void Up(Vector2 p)
        {
            if (Held) _released = Done = true;
            Cancel();
        }
        public override void Cancel()
        {
            base.Cancel();
            View.Pour(Progress, false);
        }
        public override void Finish() { }
    }

    public sealed class MixingMiniGame : CookingMiniGameBase
    {
        private Vector2 _last;
        private float _angle;
        private bool _released;

        public MixingMiniGame(GameRow row, CookingStageView view) : base(row, view) { }
        private bool Inside(Vector2 p) => p.magnitude >= Row.minRadius && p.magnitude <= Row.maxRadius;
        public override void Down(Vector2 p, bool tool)
        {
            Held = Inside(p);
            _last = p;
        }
        public override void Drag(Vector2 p)
        {
            if (!Held) return;
            if (!Inside(p)) { Held = false; return; }
            float delta = Vector2.SignedAngle(_last, p);
            _last = p;
            if (Mathf.Abs(delta) > Row.maxAngle) { Held = false; return; }
            // 추가: 정방향과 역방향을 상쇄하고, 목표를 넘어도 자동 완료하지 않는다.
            _angle += delta;
            Value = Mathf.Abs(_angle) / 360f * Row.inputRate;
            View.Stir(p, Progress);
        }
        public override void Up(Vector2 p)
        {
            if (!Held) return;
            Held = false;
            if (Value <= 0) return;
            _released = Done = true;
        }
        public override void Finish() { }
        public override string Readout => $"{Value:0.00}회";
        public override float Quality => _released ? base.Quality : 0;
    }

    public sealed class TimingMiniGame : CookingMiniGameBase
    {
        private bool _pressed;
        public TimingMiniGame(GameRow row, CookingStageView view) : base(row, view) { }
        protected override void Advance(float dt)
        {
            Value += dt * Row.inputRate;
            View.Tint(Progress);
        }
        public override void Down(Vector2 p, bool tool) { if (tool) Finish(); }
        public override void Finish() { _pressed = true; Done = true; }
        public override float Quality => _pressed ? base.Quality : 0;
    }

    public class PlacementMiniGame : CookingMiniGameBase
    {
        protected int Count;
        protected float Size;
        private float _points;
        private int _successes;
        private readonly List<Vector2> _targets = new();
        private Vector2 _offset;
        private float _distance;
        private int _nearest;
        public PlacementMiniGame(GameRow row, CookingStageView view) : base(row, view)
        {
            for (int i = 0; i < row.requiredCount; i++)
            {
                float a = i * 2 * Mathf.PI / row.requiredCount;
                var p = row.requiredCount == 1 ? Vector2.zero : new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * row.layoutRadius;
                _targets.Add(p);
                view.Mark(p, row.dropRadius);
            }
            view.ResetPiece();
        }
        public override float Progress => (float)Count / Row.requiredCount;
        public override bool InRange => CenterInside;
        protected bool CenterInside => Held && _distance <= Row.dropRadius;
        public override string Readout => Held ? (CenterInside ? "원 안" : "원 밖") :
            $"성공 {_successes}   시도 {Count}/{Row.requiredCount}";
        public override float Quality => _points / Row.requiredCount;
        public override void Down(Vector2 p, bool tool)
        {
            Held = View.PieceHit;
            if (!Held) return;
            _offset = View.PiecePosition - p;
            Size = 0;
            Drag(p);
        }
        public override void Drag(Vector2 p)
        {
            if (!Held) return;
            var center = p + _offset;
            View.MovePiece(center);
            _distance = float.PositiveInfinity;
            for (int i = 0; i < _targets.Count; i++)
            {
                float d = Vector2.Distance(center, _targets[i]);
                if (d >= _distance) continue;
                _nearest = i;
                _distance = d;
            }
        }
        protected virtual float Grade(float distance) =>
            CookingScoreCalculator.Accuracy(distance, Row.dropRadius);

        public override void Up(Vector2 p)
        {
            if (!Held) return;
            Drag(p);
            Held = false;
            // 추가: 놓을 때마다 한 번의 기회를 사용한다. 가장 가까운 목표와 비교한다.
            float quality = Grade(_distance);
            if (quality > 0) _successes++;
            _points += quality;
            _targets.RemoveAt(_nearest);
            Done = ++Count == Row.requiredCount;
            View.Place(_nearest, !Done, quality > 0);
        }
        public override void Cancel()
        {
            if (Held) View.ResetPiece();
            Held = false;
        }
    }

    public sealed class ShapingMiniGame : PlacementMiniGame
    {
        public ShapingMiniGame(GameRow row, CookingStageView view) : base(row, view) { }
        protected override void Advance(float dt)
        {
            if (!Held) return;
            Size += Row.inputRate * dt;
            View.Shape(Size / Row.targetValue);
        }
        public override float Progress => Held ? Size / Row.targetValue : 0;
        public override bool InRange => CenterInside && Mathf.Abs(Size - Row.targetValue) <= Row.tolerance;
        public override string Readout => $"{base.Readout}   크기 {Size:0.00}";
        protected override float Grade(float distance) =>
            Mathf.Min(base.Grade(distance), CookingScoreCalculator.Accuracy(Size - Row.targetValue, Row.tolerance));
    }

    // 추가: 성공 구간 안은 중앙 100점부터 경계 70점까지, 범위 밖은 0점이다.
    public static class CookingScoreCalculator
    {
        public static float Accuracy(float error, float tolerance)
        {
            float distance = Mathf.Abs(error);
            if (tolerance <= 0 || distance > tolerance) return 0;
            return Mathf.Lerp(1f, .7f, distance / tolerance);
        }

        public static float Score(float fraction, ConfigRow config) =>
            Mathf.Lerp(config.minScore, config.maxScore, Mathf.Clamp01(fraction));

        public static float Average(IEnumerable<CookingStepResult> steps)
        {
            float sum = 0, weight = 0;
            foreach (var step in steps)
            {
                sum += step.Score * step.Weight;
                weight += step.Weight;
            }
            return weight > 0 ? sum / weight : 0;
        }
    }
}
