using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WorkerAttack : MobAttack
{

    private WorkerAI workerAI;

    private float hunterAttackAnimationDelay = .6f;

    private float guardAttackAnimationDelay = .3f;
    private float guardTotalAttackAnimationTime = .4f;

    private float minerAttackAnimationDelay = .15f;
    private float minerTotalAttackAnimationTime = .5f;

    private int hunterShotCounter;
    private float creatureMissDistanceMin = 1f;
    private float creatureMissDistanceMax = 2f;
    private bool homingArrows;


    protected override void Awake() {
        base.Awake();
        workerAI = GetComponent<WorkerAI>();
        endPointOffsetIsExact = true;
        workerAI.OnJobChanged += WorkerAI_OnJobChanged;
    }

    private void Start() {
        WorkerStats.Instance.OnAttackParameterChanged += WorkerStats_OnAttackParameterChanged;
    }

    private void WorkerStats_OnAttackParameterChanged(object sender, EventArgs e) {
        RefreshAttackParameters();
    }

    private void WorkerAI_OnJobChanged(object sender, System.EventArgs e) {
        RefreshAttackParameters();
    }

    private void RefreshAttackParameters() {
        if (workerAI.GetJob() == WorkerAI.JobTypes.hunter) {
            isProjectileAttack = true;

            attackDamage = WorkerStats.Instance.GetHunterDamage();
            initialAttackDamage = WorkerStats.Instance.GetHunterDamage();
            attackCooldown = WorkerStats.Instance.GetHunterAttackCooldown();
            attackAnimationDelay = hunterAttackAnimationDelay;
        }

        if (workerAI.GetJob() == WorkerAI.JobTypes.guard) {
            isProjectileAttack = false;

            attackDamage = WorkerStats.Instance.GetGuardDamage();
            initialAttackDamage = WorkerStats.Instance.GetGuardDamage();
            attackCooldown = WorkerStats.Instance.GetGuardAttackCooldown();
            attackAnimationDelay = guardAttackAnimationDelay;
            totalAttackAnimationTime = guardTotalAttackAnimationTime;
        }

        if (workerAI.GetJob() == WorkerAI.JobTypes.miner) {
            isProjectileAttack = false;

            attackDamage = WorkerStats.Instance.GetMinerDamage();
            initialAttackDamage = WorkerStats.Instance.GetMinerDamage();
            attackCooldown = WorkerStats.Instance.GetMinerAttackCooldown();
            attackAnimationDelay = minerAttackAnimationDelay;
            totalAttackAnimationTime = minerTotalAttackAnimationTime;
        }
    }

    public override void Attack() {
        if (homingArrows) {
            // Hunters in towers never miss
            homingProjectile = true;
        }
        else {
            // Deterministic miss : one arrow missed every X arrows shot
            hunterShotCounter++;
            if (hunterShotCounter >= WorkerStats.Instance.GetHunterShotsPerMiss()) {
                hunterShotCounter = 0;
                homingProjectile = false;
            }
            else {
                homingProjectile = true;
            }
        }

        base.Attack();
    }

    protected override Vector3 GetEndPointRandomOffstetValue() {

        if (homingProjectile) {
            return Vector3.zero;
        }

        // Missed arrow : lands at a distance that depends on the target
        float missDistanceMin = creatureMissDistanceMin;
        float missDistanceMax = creatureMissDistanceMax;

        Animal animal = previousAttackTargetIDamageable as Animal;
        if (animal != null) {
            missDistanceMin = animal.GetAnimalSO().hunterMissDistanceMin;
            missDistanceMax = animal.GetAnimalSO().hunterMissDistanceMax;

            if (missDistanceMin <= 0 || missDistanceMax < missDistanceMin) {
                Debug.LogError(animal.GetAnimalSO() + " has invalid hunter miss distances");
            }
        }

        float missDistance = UnityEngine.Random.Range(missDistanceMin, missDistanceMax);
        if (UnityEngine.Random.value < .5f) {
            missDistance = -missDistance;
        }

        return new Vector3(missDistance, 0, 0);
    }

    public void SetHomingArrows() {
        homingArrows = true;
    }

    public void ResetHomingArrowsProbability() {
        homingArrows = false;

    }

}
