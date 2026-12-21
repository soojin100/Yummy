using System;
using UnityEngine;

public sealed class BattleActionController
{
    public const string BonusFeedback = "추가 행동";
    private readonly BattleConfigTable.Row _config;
    private readonly AttributeTable _attributes;
    private readonly BattleKnowledgeController _knowledge;
    private int _chain;
    public bool OneMore => _chain > 0;
    public event Action<string> Feedback;

    public BattleActionController(BattleConfigTable.Row config, AttributeTable attributes,
        BattleKnowledgeController knowledge)
    {
        _config = config;
        _attributes = attributes;
        _knowledge = knowledge;
    }

    public void Defend(GuardEmployee guard)
    {
        guard.Stats.Guarding = true;
        _chain = 0;
    }

    // null represents the normal attack. Commit only after validating ownership and targets.
    public bool TryAct(GuardEmployee guard, EnemyManager enemies, SkillTable.Row skill)
    {
        if (!guard.Stats.Alive || !enemies.HasSurvivor ||
            (skill != null && Array.IndexOf(guard.Skills, skill) < 0)) return false;

        var target = skill?.TargetType ?? SkillTarget.SingleEnemy;
        if (target == SkillTarget.Self)
        {
            if (skill.EffectType != SkillEffect.Buff || skill.BuffType != SkillBuff.DefenseUp ||
                skill.BuffDuration <= 0 || !guard.Stats.Spend(skill.SPCost)) return false;
            guard.Stats.BoostDefense(skill.BuffValue, skill.BuffDuration);
            _chain = 0;
            return true;
        }

        if (target == SkillTarget.SingleEnemy && (!enemies.Selected || !enemies.Selected.Stats.Alive))
            return false;
        if (skill != null && (skill.EffectType != SkillEffect.Damage || skill.HitCount <= 0 ||
            !guard.Stats.Spend(skill.SPCost))) return false;

        bool weak = false;
        foreach (var enemy in enemies.Members)
        {
            if (!enemy.Stats.Alive || (target == SkillTarget.SingleEnemy && enemy != enemies.Selected))
                continue;
            weak |= Strike(guard, enemy, false, skill) == Affinity.Weak;
            enemies.RemoveIfDefeated(enemy);
        }

        float chance = _chain == 0 ? _config.FirstWeaknessChainRate :
            Mathf.Min(_config.WeaknessChainRate, _config.MaxWeaknessChainRate);
        _chain = weak && enemies.HasSurvivor && BattleCalculator.Roll(chance) ? _chain + 1 : 0;
        if (OneMore) Feedback?.Invoke(BonusFeedback);
        return true;
    }

    // 추가: 자동 전투는 발견한 상성만 이용한다. 실제 타격과 SP 소모는 TryAct에서 처리한다.
    public SkillTable.Row ChooseAttack(GuardEmployee guard, EnemyManager enemies, out EnemyBase target)
    {
        SkillTable.Row best = null;
        EnemyBase chosen = null;
        int bestDamage = -1;

        void Consider(SkillTable.Row skill)
        {
            var attribute = skill?.Attribute ?? guard.Attribute;
            bool all = skill?.TargetType == SkillTarget.AllEnemies;
            bool focusWeak = false;
            int total = 0, highest = -1;
            EnemyBase focus = null;
            foreach (var enemy in enemies.Members)
            {
                if (!enemy.Stats.Alive) continue;
                var known = _knowledge.Find(enemy);
                bool weak = attribute != AttributeType.None && known.Weakness == attribute;
                float rate = weak || (attribute != AttributeType.None && known.Resistance == attribute)
                    ? _attributes.Rate(attribute, enemy.Data.Attribute) : 1f;
                int hit = BattleCalculator.Damage(guard.Stats, enemy.Stats, _config.MinimumDamage,
                    skill?.PowerRate ?? 1f, rate);
                int damage = Mathf.Min(enemy.Stats.HP, hit * (skill?.HitCount ?? 1));
                total += damage;
                if (focus == null || (weak && !focusWeak) || (weak == focusWeak && damage > highest))
                {
                    focus = enemy;
                    focusWeak = weak;
                    highest = damage;
                }
            }
            int score = all ? total : highest;
            if (!focus || score < bestDamage ||
                (score == bestDamage && (skill?.SPCost ?? 0) >= (best?.SPCost ?? 0))) return;
            bestDamage = score;
            chosen = focus;
            best = skill;
        }

        Consider(null);
        foreach (var skill in guard.Skills)
            if (skill.EffectType == SkillEffect.Damage && skill.TargetType != SkillTarget.Self &&
                skill.HitCount > 0 && skill.SPCost >= 0 && skill.SPCost <= guard.Stats.SP)
                Consider(skill);
        target = chosen;
        return best;
    }

    public void EnemyAttack(EnemyBase enemy, GuardEmployee guard)
    {
        if (enemy.Stats.Alive && guard.Stats.Alive) Strike(guard, enemy, true, null);
    }

    private Affinity Strike(GuardEmployee guard, EnemyBase enemy, bool incoming, SkillTable.Row skill)
    {
        var attacker = incoming ? enemy.Stats : guard.Stats;
        var target = incoming ? guard.Stats : enemy.Stats;
        var attack = incoming ? enemy.Data.Attribute : (skill?.Attribute ?? guard.Attribute);
        float rate = _attributes.Rate(attack, incoming ? guard.Attribute : enemy.Data.Attribute);
        var affinity = AttributeTable.Classify(rate);
        // 추가: 한 행동 내 동일 대상의 타격별 공격력과 방어력은 일정하다.
        int damage = BattleCalculator.Damage(attacker, target, _config.MinimumDamage, skill?.PowerRate ?? 1f, rate);
        int hits = skill?.HitCount ?? 1;
        for (int i = 0; i < hits && target.Alive; i++)
            target.TakeDamage(damage);

        if (affinity != Affinity.Neutral)
            Feedback?.Invoke(affinity == Affinity.Weak ? "약점 공격" : "저항");
        if (_knowledge.Observe(enemy, attack, affinity, incoming))
            Feedback?.Invoke("속성 발견");
        return affinity;
    }
}
