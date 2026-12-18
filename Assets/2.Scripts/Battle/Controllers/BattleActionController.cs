using System;
using UnityEngine;

public sealed class BattleActionController
{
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
        if (OneMore) Feedback?.Invoke("ONE MORE");
        return true;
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
        for (int i = 0; i < (skill?.HitCount ?? 1) && target.Alive; i++)
            target.TakeDamage(BattleCalculator.Damage(attacker, target, _config.MinimumDamage,
                skill?.PowerRate ?? 1f, rate));

        if (affinity != Affinity.Neutral)
            Feedback?.Invoke(affinity == Affinity.Weak ? "WEAK" : "RESIST");
        if (_knowledge.Observe(enemy, attack, affinity, incoming))
            Feedback?.Invoke("DISCOVERED");
        return affinity;
    }
}
