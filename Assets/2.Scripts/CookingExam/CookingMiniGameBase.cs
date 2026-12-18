// 추가: 조리 미니게임의 공통 동작과 계량, 섞기, 타이밍, 배치, 성형 구현.
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge.CookingExam
{
    public abstract class CookingMiniGameBase
    {
        protected readonly GameRow Row;
        protected readonly CookingStageView View;
        protected float Value;
        protected bool Held;
        public bool Done { get; protected set; }
        public float TimeUsed { get; private set; }
        public virtual float Progress => Value / Row.targetValue;
        public virtual string Readout => $"{Value:0.0} / {Row.targetValue:0.0}";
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
            if (TimeUsed >= Row.duration) Done = true;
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
        public MeasuringMiniGame(GameRow row, CookingStageView view) : base(row, view) => view.Pour(0, false);
        public override void Down(Vector2 p, bool tool) => Held = tool;
        protected override void Advance(float dt)
        {
            if (Held) Value += Row.inputRate * dt;
            View.Pour(Progress, Held);
        }
        public override void Up(Vector2 p)
        {
            if (Held) Done = true;
            Held = false;
            View.Pour(Progress, false);
        }
        public override void Finish() { }
    }

    public sealed class MixingMiniGame : CookingMiniGameBase
    {
        private Vector2 _last;
        private float _angle;

        public MixingMiniGame(GameRow row, CookingStageView view) : base(row, view) { }
        private bool Inside(Vector2 p) => p.magnitude >= Row.minRadius && p.magnitude <= Row.maxRadius;
        public override void Down(Vector2 p, bool tool)
        {
            Held = Inside(p);
            _last = p;
            _angle = 0;
        }
        public override void Drag(Vector2 p)
        {
            if (!Held) return;
            if (!Inside(p)) { Held = false; return; }
            float delta = Vector2.SignedAngle(_last, p);
            _last = p;
            if (Mathf.Abs(delta) > Row.maxAngle) { Held = false; return; }
            // Count uninterrupted turns in either direction. Reversing undoes partial rotation.
            _angle += delta;
            if (Mathf.Abs(_angle) >= 360f)
            {
                Value += Row.inputRate;
                _angle -= Mathf.Sign(_angle) * 360f;
            }
            View.Stir(p, Progress);
            if (Turns >= Row.targetValue) Done = true;
        }
        private float Turns => Value + Mathf.Abs(_angle) / 360f * Row.inputRate;
        public override float Progress => Turns / Row.targetValue;
        public override string Readout => $"{Turns:0.0} / {Row.targetValue:0.#} 회";
        public override float Quality => CookingScoreCalculator.Accuracy(Mathf.Min(0, Turns - Row.targetValue), Row.tolerance);
    }

    public sealed class TimingMiniGame : CookingMiniGameBase
    {
        private bool _pressed;
        public TimingMiniGame(GameRow row, CookingStageView view) : base(row, view) { }
        protected override void Advance(float dt)
        {
            Value += dt * Row.inputRate;
            if (Row.Motion == FinishMotion.Flip) View.Brown(Progress);
            else View.Heat(Progress);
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
        private readonly List<Vector2> _targets = new();
        private Vector2 _offset;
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
        public override string Readout => $"{Count} / {Row.requiredCount}";
        public override float Quality => _points / Row.requiredCount;
        public override void Down(Vector2 p, bool tool)
        {
            Held = View.PieceHit;
            if (!Held) return;
            _offset = View.PiecePosition - p;
            Size = 0;
        }
        public override void Drag(Vector2 p)
        {
            if (Held) View.MovePiece(p + _offset);
        }
        protected virtual float Grade(float distance) =>
            CookingScoreCalculator.Accuracy(distance - Row.targetValue, Row.tolerance);

        public override void Up(Vector2 p)
        {
            if (!Held) return;
            Drag(p);
            Held = false;
            int best = -1;
            float distance = Row.dropRadius;
            for (int i = 0; i < _targets.Count; i++)
            {
                float d = Vector2.Distance(View.PiecePosition, _targets[i]);
                if (d > distance) continue;
                best = i;
                distance = d;
            }
            if (best < 0) { View.ResetPiece(); return; }
            _points += Grade(distance);
            _targets.RemoveAt(best);
            Done = ++Count == Row.requiredCount;
            View.Place(best, !Done);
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
        public override string Readout => $"{base.Readout}   크기 {Size:0.0} / {Row.targetValue:0.0}";
        protected override float Grade(float distance) =>
            CookingScoreCalculator.Accuracy(Size - Row.targetValue, Row.tolerance);
    }
}
