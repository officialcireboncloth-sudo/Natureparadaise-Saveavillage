using UnityEngine;

/// <summary>
/// The dog as a protector, and the tamed wild animals beside it (PersonalAnimal.Wild.cs). While it follows the player it runs at any wild animal that is after them, barks (the animals
/// near it then go for the dog for a few seconds, see <see cref="Quarry.Lure"/>) and bites. It has HP that comes back
/// slowly by itself. Down to a quarter it is badly hurt: it runs home at once, lies there and answers no whistle until it
/// is given animal medicine (<see cref="CompanionCommandPanel"/>).
/// </summary>
public sealed partial class PersonalAnimal
{
    const float GuardReach = 17f, GuardTether = 24f, BarkReach = 7f, BarkEvery = 6.5f, BiteEvery = 1.25f, LungeSeconds = .34f, BadlyHurt = .25f, RunOffSeconds = 4f;

    /// <summary>With the player and fit to fight: wild animals can be drawn away by it.</summary>
    public bool Guards => guarding && !wounded && isActiveAndEnabled;
    bool guarding;

    float guardHealth = -1f, guardHurtAt = -100f, nextBark, nextBite, lungeAt = -10f, nextLook, runOffUntil = -1f;
    bool wounded, bitten, closeUp, posed;
    Vector3 hurtFrom, modelRest;
    Quarry foe;
    HeadBar guardBar;
    static readonly Collider[] GuardObstacles = new Collider[8];

    public bool CanGuard => species == CompanionSpecies.Dog || wild != null;
    string CallName => CompanionCommandPanel.LocalizedName(this);
    /// <summary>More love makes a tougher dog: 100 to 180.</summary>
    public float GuardMaxHealth => wild != null ? wildMost + heartPoints * .06f : 100f + heartPoints * .08f;
    public float GuardHealth => guardHealth < 0f ? GuardMaxHealth : Mathf.Min(guardHealth, GuardMaxHealth);
    /// <summary>Badly hurt: stays at home until it gets medicine.</summary>
    public bool NeedsMedicine => CanGuard && wounded;
    public string GuardReport => $"{CallName} HP {GuardHealth:0}/{GuardMaxHealth:0} {(wounded ? "sekarat" : foe != null ? "melawan " + foe.Name : "tenang")} {command}";

    /// <summary>True while the dog is fighting, running off or lying hurt: the normal following waits.</summary>
    bool GuardStep(float dt)
    {
        float now = Time.time;
        if (wounded) { guarding = false; foe = null; return Hurting(now, dt); }
        bool guards = command == CompanionCommand.Follow && followTarget != null;
        guarding = guards;
        if (now - guardHurtAt > 9f && guardHealth >= 0f)
        {
            // Resting at home it gets well sooner.
            guardHealth += dt * GuardMaxHealth * (wild == null ? .008f : command == CompanionCommand.Stay ? .02f : .0015f);
            if (guardHealth >= GuardMaxHealth) guardHealth = -1f;
        }
        if (!guards) { foe = null; Rest(); return false; }
        if (now >= nextLook) { nextLook = now + .25f; foe = Threat(); if (foe == null) closeUp = false; }
        if (foe == null || foe.Dead || foe.Weak || foe.Gone || foe.Root == null) { foe = null; Rest(); return false; }

        path = null;
        CancelSafeArrival();
        Vector3 to = foe.Root.position - transform.position;
        to.y = 0f;
        float distance = to.magnitude, touch = foe.Radius + .5f + (wild != null ? wild.Nature.reach : 0f);
        Vector3 way = distance > .01f ? to / distance : transform.forward;
        // A little room between coming closer and stopping, so it does not change its gait all the time.
        closeUp = distance < touch + (closeUp ? .7f : .1f);
        Bark(now);
        if (!closeUp)
        {
            if (Dash(way, wild != null ? wild.Nature.run : 6.2f, dt)) ApplyAnimation(true, true);
            // The water or a fence is between them: it stands there and barks.
            else { Face(way, dt); Standing(now); }
        }
        else
        {
            Face(way, dt);
            Standing(now);
            if (now >= nextBite) { if (wild != null) wild.Bite(); nextBite = now + BitePause * Random.Range(.9f, 1.15f); lungeAt = now; bitten = false; }
        }
        float lunge = (now - lungeAt) / LungeSeconds;
        if (!bitten && lunge is > .4f and < 1f && distance < touch + 1f)
        {
            bitten = true;
            Vector3 mouth = Vector3.Lerp(transform.position, foe.Root.position, .7f) + Vector3.up * .4f;
            foe.Hit(BiteStrength, transform.position, mouth, false);
            HuntSounds.Play(HuntSounds.Kind.Hit, mouth, .35f, 1.25f);
            HuntEffects.Impact(mouth, (foe.Root.position - transform.position).normalized, .2f, false, foe.Dead);
            HuntEffects.Flash(foe.Root);
            if (foe.Dead) HuntSounds.Play(HuntSounds.Kind.Down, mouth, .5f);
        }
        Lunge(lunge);
        return true;
    }

    // The nearest wild animal that is after the player.
    Quarry Threat()
    {
        if (ArenaMatch.Busy) return null; // a match among friends
        Quarry best = null;
        float least = float.MaxValue;
        foreach (Quarry q in Quarry.All)
        {
            // The tamed ones also go for what the player has just hit; none of them touches one that has given in.
            if (q.Dead || q.Weak || q.Gone || !q.Roused && !(wild != null && Time.time - q.HurtAt < 6f) || q.Cover <= 0f || q.Root == null) continue;
            float player = (q.Root.position - followTarget.position).magnitude, own = (q.Root.position - transform.position).magnitude;
            if (player > GuardReach || own > GuardTether) continue;
            // Stays with the one it has unless another is clearly nearer.
            float cost = player + own * .5f - (q == foe ? 3f : 0f);
            if (cost < least) { least = cost; best = q; }
        }
        return best;
    }

    void Bark(float now)
    {
        if (now < nextBark || foe == null || (foe.Root.position - transform.position).magnitude > BarkReach) return;
        nextBark = now + BarkEvery;
        Voice();
        // The strongest are not fooled for long.
        foreach (Quarry q in Quarry.All)
            if (!q.Dead && q.Roused && q.Root != null && (q.Root.position - transform.position).magnitude < BarkReach) q.Lure(Mathf.Lerp(5.5f, 3f, Quarry.SkillOf(q.Level)), this);
    }

    /// <summary>A wild animal got the dog instead of the player.</summary>
    public void TakeBite(float amount, Vector3 from)
    {
        if (!CanGuard || wounded || !enabled) return;
        if (wild != null) { WildBitten(amount); return; }
        amount = Mathf.Max(1f, Mathf.Round(amount * .8f));
        guardHealth = Mathf.Max(1f, GuardHealth - amount);
        guardHurtAt = Time.time;
        hurtFrom = from;
        HuntEffects.Impact(transform.position + Vector3.up * (BodyHeight * .6f), Vector3.zero, .1f, false, false);
        HuntEffects.Flash(transform);
        HuntSounds.Play(HuntSounds.Kind.Hit, transform.position, .4f, 1.2f);
        if (guardHealth > GuardMaxHealth * BadlyHurt) return;
        wounded = true;
        guarding = false;
        foe = null;
        command = CompanionCommand.GoHome;
        path = null;
        CancelSafeArrival();
        if (runInRoutine != null) { StopCoroutine(runInRoutine); runInRoutine = null; }
        runOffUntil = Time.time + RunOffSeconds;
        HuntSounds.Play("Hewan/Anjing Merintih", transform.position, .6f);
        GameplayInfoPanel.Notify($"{CallName} sekarat dan lari pulang! Obati dengan Animal Medicine di rumah.", 4f);
    }

    // Away from the fight first; once out of the way it is at home, however far that is.
    bool Hurting(float now, float dt)
    {
        Rest();
        if (runOffUntil > 0f)
        {
            Vector3 home = homePoint != null ? homePoint.position : homePosition, away = transform.position - hurtFrom, homeward = home - transform.position;
            away.y = homeward.y = 0f;
            Vector3 way = (away.normalized * 1.4f + homeward.normalized).normalized;
            bool there = homeward.magnitude < 1.5f;
            if (!there && now < runOffUntil && Dash(way.sqrMagnitude > .01f ? way : transform.forward, 5.6f, dt)) { ApplyAnimation(true, true); return true; }
            if (!there && now < runOffUntil - RunOffSeconds + 1.2f) { ApplyAnimation(false, false); return true; }
            if (!there) transform.position = TryGround(home, out Vector3 ground) ? ground : home;
            runOffUntil = -1f;
        }
        command = CompanionCommand.Stay;
        if (!TreadWater()) LieDown();
        return true;
    }

    void LieDown()
    {
        HuntingItems items = HuntingItems.Load();
        if (items != null && items.dogLie != null) ApplyController(items.dogLie); else ApplyAnimation(false, false);
    }

    void Standing(float now)
    {
        if (wild != null) { wild.Paddling = false; wild.Alert = true; return; }
        HuntingItems items = HuntingItems.Load();
        if (items != null && items.dogBark != null) ApplyController(items.dogBark); else ApplyAnimation(false, false);
    }

    void Face(Vector3 way, float dt) => transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-12f * dt));

    /// <summary>Straight there over dry ground, round trees and rocks. False when there is no way on.</summary>
    bool Dash(Vector3 way, float speed, float dt)
    {
        for (int turn = 0; turn <= 105; turn += 35)
            for (int side = -1; side <= (turn == 0 ? -1 : 1); side += 2)
            {
                Vector3 dir = Quaternion.Euler(0f, turn * side, 0f) * way, next = transform.position + dir * (speed * dt);
                if (!AnimalWalkingPath.Ground(next, transform, null, out Vector3 ground, false)) continue;
                if (FishingWaterSurface.TrySample(ground, out float surface, out _) && surface - FishingWaterSurface.GroundHeight(ground) > .3f && ground.y < surface + .15f) continue;
                if (!Open(ground + dir * .4f + Vector3.up * .55f)) continue;
                transform.position = ground;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-10f * dt));
                return true;
            }
        return false;
    }

    bool Open(Vector3 at)
    {
        int count = Physics.OverlapSphereNonAlloc(at, .3f, GuardObstacles, ~PlayerWadingLimit.WaterLayerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = GuardObstacles[i];
            if (c is TerrainCollider or CharacterController || c.transform.IsChildOf(transform) || c.GetComponentInParent<FieldArea>() != null) continue;
            return false;
        }
        return true;
    }

    // The jump at the enemy: the model leaves its place for a moment, the body stays.
    void Lunge(float t)
    {
        Transform model = wild != null ? wild.Body : animator != null && animator.transform != transform ? animator.transform : null;
        if (model == null) return;
        if (!posed) { if (t is < 0f or >= 1f) return; modelRest = model.localPosition; posed = true; }
        float k = Mathf.Clamp01(t), scale = Mathf.Max(.01f, transform.lossyScale.y);
        model.localPosition = modelRest + (Vector3.forward * (.42f * Mathf.Sin(k * Mathf.PI)) + Vector3.up * (.2f * Mathf.Sin(k * Mathf.PI))) / scale;
    }

    void Rest()
    {
        if (!posed) return;
        posed = false;
        if (wild != null) wild.Body.localPosition = modelRest; else if (animator != null) animator.transform.localPosition = modelRest;
    }

    void ShowGuardBar()
    {
        if (!CanGuard) return;
        bool show = foe != null || wounded || Time.time - guardHurtAt < 7f;
        Camera view = show ? Camera.main : null;
        if (view == null) { guardBar?.Hide(); return; }
        guardBar ??= new HeadBar(true);
        guardBar.Show(view, transform.position + Vector3.up * (BodyHeight + .16f), GuardHealth, GuardMaxHealth, WildLevel, wounded ? $"{CallName} <color=#FF8F5E>sekarat</color>" : CallName);
    }

    /// <summary>The weakest animal medicine in the bag, or null.</summary>
    public static ItemSO MedicineIn(Inventory bag)
    {
        AnimalCareCatalog care = AnimalCareCatalog.Load();
        if (bag == null || care == null) return null;
        for (var level = AnimalMedicineLevel.Basic; level <= AnimalMedicineLevel.Premium; level++)
        {
            ItemSO item = care.Medicine(level);
            if (item != null && bag.GetCount(item) > 0) return item;
        }
        return null;
    }

    /// <summary>One medicine: the plain one gives back half of the HP, the strong one most of it, the premium one all. Any
    /// of them gets a badly hurt dog on its feet again.</summary>
    public bool Treat(Inventory bag, out string message)
    {
        if (GuardHealth >= GuardMaxHealth) { message = $"{CallName} sehat."; return false; }
        ItemSO item = MedicineIn(bag);
        if (item == null) { message = "Animal Medicine tidak ada di tas. Beli di toko hewan."; return false; }
        if (!bag.Remove(item, 1)) { message = "Obat gagal dipakai."; return false; }
        float share = item.animalMedicineLevel switch { AnimalMedicineLevel.Premium => 1f, AnimalMedicineLevel.Strong => .8f, _ => .5f };
        guardHealth = GuardHealth + GuardMaxHealth * share;
        if (guardHealth >= GuardMaxHealth) guardHealth = -1f;
        bool saved = wounded;
        wounded = false;
        runOffUntil = -1f;
        guardHurtAt = -100f;
        if (saved) { command = CompanionCommand.Stay; ApplyAnimation(false, false); }
        if (GuardHealth > GuardMaxHealth * .5f) warned = false;
        AddHeart(5);
        FarmActionEffects.Burst(FarmEffect.Harvest, transform.position + Vector3.up * .5f, sound: false);
        HuntSounds.Play(HuntSounds.Kind.Collect, transform.position, .5f);
        message = saved ? $"{CallName} sembuh dan siap menemanimu lagi." : $"{CallName} diobati.";
        return true;
    }

    void ForgetGuard()
    {
        guarding = false;
        foe = null;
        Rest();
        guardBar?.Hide();
    }
}
