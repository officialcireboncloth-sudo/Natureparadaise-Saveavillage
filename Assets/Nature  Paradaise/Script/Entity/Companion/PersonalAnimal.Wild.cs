using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Wild animals that were nursed when they were weak (<see cref="Quarry.Weak"/>, <see cref="MercyPrompt"/>): at most three.
/// They follow, fight beside the player, come when called and go home when told. Food gives them HP back. Unlike the dog
/// they do not run off when badly hurt: one that falls is gone for good, so sending it home in time matters.
/// </summary>
public sealed partial class PersonalAnimal
{
    public const int MostWild = 3;
    const float LowHealth = .3f;

    WildPet wild;
    float wildMost, leaveUntil = -1f, wildPace, detourUntil, stuckAt, nextRunIn;
    Vector3 stuckFrom;
    bool trotting, warned;

    public WildPet Wild => wild;
    public bool IsWildPet => wild != null;
    public int WildLevel => wild != null ? wild.Level : 0;
    public string KindLabel => wild != null ? $"{wild.Nature.name} Lv.{wild.Level}" : species.ToString();

    public static int WildCount
    {
        get { int n = 0; foreach (PersonalAnimal a in Registry) if (a != null && a.wild != null) n++; return n; }
    }

    // ---- Joining and leaving ----

    /// <summary>How much food (or one medicine) it takes to nurse an animal of this level.</summary>
    public static int NursingCost(int level) => 1 + (level - 1) / 5;

    /// <summary>What would be used to nurse this animal now: its food, else an animal medicine. Null when the bag has neither.</summary>
    public static ItemSO NursingItem(Inventory bag, Quarry animal, out int count)
    {
        count = NursingCost(animal.Level);
        ItemSO food = WildPet.FoodIn(bag, animal.Kind, count, out _);
        if (food != null) return food;
        count = 1;
        return MedicineIn(bag);
    }

    /// <summary>The weak animal gets up as a companion of the player.</summary>
    public static bool Nurse(Quarry animal, PlayerController player, out string message)
    {
        message = null;
        if (animal == null || !animal.Weak || player == null) return false;
        if (WildCount >= MostWild) { message = $"Kamu sudah merawat {MostWild} hewan. Lepaskan satu dulu lewat menu hewannya."; return false; }
        var bag = player.GetComponent<Inventory>();
        ItemSO item = NursingItem(bag, animal, out int count);
        if (item == null) { message = $"Butuh {NursingCost(animal.Level)} makanan: {WildPet.Diet(animal.Kind)}. Bisa juga 1 Animal Medicine."; return false; }
        string name = WildPet.Of(animal.Kind).name;
        for (int i = 2; Named(name); i++) name = $"{WildPet.Of(animal.Kind).name} {i}";
        PersonalAnimal pet = Make("wild/" + System.Guid.NewGuid().ToString("N"), name, animal.Kind, animal.Level, animal.Root.localScale.x, 60f + animal.MaxHealth, animal.Root.position, animal.Root.eulerAngles.y);
        if (pet == null) { message = "Hewan ini tidak bisa dirawat."; return false; }
        bag.Remove(item, count);
        animal.Take();
        pet.homePosition = HomeSpot(WildCount - 1, player.transform.position);
        pet.guardHealth = pet.GuardMaxHealth * .5f;
        pet.AddHeart(50);
        pet.SetActiveCompanion();
        pet.followTarget = player.transform;
        pet.command = CompanionCommand.Follow;
        FarmActionEffects.Burst(FarmEffect.Harvest, pet.transform.position + Vector3.up * .6f, sound: false);
        HuntSounds.Play(HuntSounds.Kind.Collect, pet.transform.position, .5f);
        message = $"{name} sekarang hewanmu ({WildCount}/{MostWild}). Tahan V untuk memanggil atau menyuruhnya pulang.";
        return true;
    }

    static bool Named(string name)
    {
        foreach (PersonalAnimal a in Registry) if (a != null && a.displayName == name) return true;
        return false;
    }

    static PersonalAnimal Make(string id, string name, WildKind kind, int level, float size, float most, Vector3 at, float yaw)
    {
        var root = new GameObject(name);
        // Awake needs the identity, so it stays asleep until that is filled in.
        root.SetActive(false);
        root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        var body = root.AddComponent<WildPet>();
        if (!body.Build(kind, level, size)) { Destroy(root); return null; }
        var pet = root.AddComponent<PersonalAnimal>();
        pet.wild = body;
        pet.companionId = id;
        pet.displayName = name;
        pet.species = CompanionSpecies.Other;
        pet.tamed = true;
        pet.activeCompanion = false;
        pet.wildMost = Mathf.Max(30f, most);
        pet.homePosition = at;
        pet.normalSpeed = body.Nature.run * .82f;
        pet.highHeartSpeed = body.Nature.run;
        root.SetActive(true);
        return pet;
    }

    // Beside the dog, or whichever animal of the player has a home.
    static Vector3 HomeSpot(int place, Vector3 fallback)
    {
        PersonalAnimal host = null;
        foreach (PersonalAnimal a in Registry) if (a != null && a.wild == null && a.tamed && (host == null || a.species == CompanionSpecies.Dog)) host = a;
        if (host == null) return fallback;
        Vector3 middle = host.homePoint != null ? host.homePoint.position : host.homePosition;
        for (int i = 0; i < 10; i++)
        {
            Vector3 spot = middle + Quaternion.Euler(0f, place * 120f + i * 37f, 0f) * Vector3.forward * (3.4f + i * .3f);
            if (host.TryGround(spot, out Vector3 ground) && Mathf.Abs(ground.y - middle.y) < 1.5f) return ground;
        }
        return middle;
    }

    /// <summary>Set free: it runs off and there is room for another.</summary>
    public void Release()
    {
        if (wild == null) return;
        PlayerController player = FindFirstObjectByType<PlayerController>();
        GameplayInfoPanel.Notify($"{CallName} dilepas kembali ke alam.", 2.8f);
        enabled = false;
        wild.Leave(player != null ? transform.position - player.transform.position : transform.forward);
    }

    void Perish()
    {
        GameplayInfoPanel.Notify($"{CallName} gugur melindungimu. Ia tidak bisa kembali.", 4.5f);
        HuntSounds.Play(HuntSounds.Kind.Down, transform.position, .6f);
        guardBar?.Empty();
        // Out of the list at once: it is not saved any more, only its body stays for a moment.
        enabled = false;
        wild.Fall();
    }

    static void DropWild()
    {
        foreach (PersonalAnimal a in new List<PersonalAnimal>(Registry))
            if (a != null && a.wild != null) { a.gameObject.SetActive(false); Destroy(a.gameObject); }
    }

    // They outlive a change of scene, but not the way back to the main menu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void WatchScenes()
    {
        SceneManager.sceneLoaded -= LeaveMenu;
        SceneManager.sceneLoaded += LeaveMenu;
    }
    static void LeaveMenu(Scene scene, LoadSceneMode mode) { if (scene.name == "MainMenu") DropWild(); }

    static void RaiseSaved(List<PersonalAnimalSaveData> data)
    {
        DropWild();
        if (data == null) return;
        foreach (PersonalAnimalSaveData saved in data)
            if (saved.wildKind != WildKind.None && WildCount < MostWild)
                Make(saved.companionId, saved.displayName, saved.wildKind, Mathf.Max(1, saved.wildLevel), saved.wildSize, saved.wildMost, new Vector3(saved.x, saved.y, saved.z), 0f);
    }

    // ---- Food ----

    /// <summary>One meal from the bag: HP back, and a little closer to the player.</summary>
    public bool Feed(Inventory bag, out string message)
    {
        message = null;
        if (wild == null) return false;
        if (GuardHealth >= GuardMaxHealth) { message = $"{CallName} sudah kenyang dan sehat."; return false; }
        ItemSO food = WildPet.FoodIn(bag, wild.Kind, 1, out float share);
        if (food == null || !bag.Remove(food, 1)) { message = $"Tidak ada makanan. {CallName} makan {WildPet.Diet(wild.Kind)}."; return false; }
        float before = GuardHealth;
        guardHealth = GuardHealth + GuardMaxHealth * share;
        if (guardHealth >= GuardMaxHealth) guardHealth = -1f;
        if (GuardHealth > GuardMaxHealth * .5f) warned = false;
        AddHeart(8);
        wild.Bite();
        FarmActionEffects.Burst(FarmEffect.Harvest, transform.position + Vector3.up * .5f, sound: false);
        HuntSounds.Play(HuntSounds.Kind.Collect, transform.position, .45f);
        message = $"{CallName} makan {food.itemName}: +{GuardHealth - before:0} HP";
        return true;
    }

    // ---- Following and going home ----

    bool WildStep(float dt)
    {
        float now = Time.time;
        wild.Alert = wild.Paddling = false;
        if (command == CompanionCommand.Stay) { leaveUntil = -1f; wildPace = 0f; return false; }
        if (command == CompanionCommand.GoHome) { Homeward(now, dt); return true; }
        leaveUntil = -1f;
        if (followTarget == null)
        {
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player == null) return true;
            followTarget = player.transform;
        }
        // It waits outside while the player is in a house.
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior) { ApplyAnimation(false, false); return true; }
        Vector3 to = followTarget.position - transform.position;
        to.y = 0f;
        float distance = to.magnitude, gap = 2.2f + wild.Nature.reach;
        Vector3 way = distance > .01f ? to / distance : transform.forward;
        if (distance > 45f && runInRoutine == null && now >= nextRunIn)
        {
            nextRunIn = now + 7f;
            runInRoutine = StartCoroutine(RunInFromAfar(followTarget, -way));
        }
        if (distance > gap + 1.5f) trotting = true; else if (distance < gap) trotting = false;
        // The three do not stand in one another.
        Vector3 aside = Vector3.zero;
        foreach (PersonalAnimal other in Registry)
        {
            if (other == null || other == this || other.command != CompanionCommand.Follow) continue;
            Vector3 off = transform.position - other.transform.position;
            off.y = 0f;
            float room = 2.2f + wild.Nature.reach;
            if (off.sqrMagnitude < room * room) aside += off.sqrMagnitude > .001f ? off.normalized * (1f - off.magnitude / room) : transform.right;
        }
        bool crowded = aside.magnitude > .3f;
        if (!trotting && !crowded)
        {
            wildPace = 0f;
            if (!TreadWater()) ApplyAnimation(false, false);
            return true;
        }
        float goal = !trotting ? 1.1f : distance > 10f ? MoveSpeed * 1.25f : Mathf.Lerp(1.6f, MoveSpeed, Mathf.InverseLerp(gap, gap + 3.5f, distance));
        wildPace = Mathf.MoveTowards(wildPace, goal, dt * 9f);
        way = (trotting ? way + aside * 1.2f : aside).normalized;
        Stride(way, followTarget.position - (trotting ? to / Mathf.Max(.1f, distance) * gap : Vector3.zero), distance, now, dt);
        return true;
    }

    // Straight there while the ground allows; else the slower search round water and walls.
    void Stride(Vector3 way, Vector3 goal, float distance, float now, float dt)
    {
        if (now >= detourUntil && Dash(way, wildPace, dt))
        {
            path = null;
            CancelSafeArrival();
            if (now - stuckAt > 1.4f)
            {
                if (wildPace > 1.5f && (transform.position - stuckFrom).magnitude < .6f) detourUntil = now + 3.5f;
                stuckAt = now;
                stuckFrom = transform.position;
            }
            ApplyAnimation(true, wildPace > 3f);
            return;
        }
        if (now >= detourUntil) detourUntil = now + 2.5f;
        MoveTo(goal, distance);
    }

    void Homeward(float now, float dt)
    {
        Vector3 home = homePoint != null ? homePoint.position : homePosition, to = home - transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        if (leaveUntil < 0f) { leaveUntil = now + (distance < 30f ? 16f : 5.5f); detourUntil = 0f; }
        bool there = distance < 1f;
        // Far away it runs out of sight first; the rest of the way nobody sees.
        if (!there && now < leaveUntil)
        {
            wildPace = Mathf.MoveTowards(wildPace, MoveSpeed, dt * 9f);
            Vector3 way = to / distance;
            if (distance >= 30f) { if (Dash(way, wildPace, dt)) ApplyAnimation(true, true); else { ApplyAnimation(false, false); leaveUntil -= dt * 2f; } }
            else Stride(way, home, distance, now, dt);
            return;
        }
        if (!there) transform.position = TryGround(home, out Vector3 ground) ? ground : home;
        leaveUntil = -1f;
        wildPace = 0f;
        path = null;
        CancelSafeArrival();
        command = CompanionCommand.Stay;
        if (distance > 30f) GameplayInfoPanel.Notify($"{CallName} sampai di rumah dan beristirahat.", 2.4f);
    }

    // ---- In the fight ----

    /// <summary>A wild animal got this one. At nothing left it dies, there is no running off as the dog does.</summary>
    void WildBitten(float amount)
    {
        guardHealth = Mathf.Max(0f, GuardHealth - Mathf.Max(1f, Mathf.Round(amount * .8f)));
        guardHurtAt = Time.time;
        HuntEffects.Impact(transform.position + Vector3.up * (BodyHeight * .6f), Vector3.zero, .12f, false, guardHealth <= 0f);
        HuntEffects.Flash(transform);
        HuntSounds.Play(HuntSounds.Kind.Hit, transform.position, .4f, 1.1f);
        if (guardHealth <= 0f) { Perish(); return; }
        if (warned || guardHealth > GuardMaxHealth * LowHealth) return;
        warned = true;
        GameplayInfoPanel.Notify($"{CallName} hampir mati! Suruh pulang (tahan V) atau beri makan.", 4f);
    }

    float BiteStrength => wild != null ? wild.Nature.bite * (1f + .1f * (wild.Level - 1)) + heartPoints * .003f : 5f + heartPoints * .005f;
    float BitePause => wild != null ? wild.Nature.pause : BiteEvery;

    void Voice()
    {
        if (wild == null)
        {
            HuntSounds.Play("Hewan/Anjing", transform.position, .55f);
            HeadWord.Show(transform.position + Vector3.up * (BodyHeight + .5f), "Guk! Guk!");
            return;
        }
        WildPet.Trait nature = wild.Nature;
        if (nature.sound != null) HuntSounds.Play(nature.sound, transform.position, .5f, nature.pitch);
        else if (nature.word.Length > 0) HuntSounds.Play(HuntSounds.Kind.Growl, transform.position, .45f, nature.pitch);
        if (nature.word.Length > 0) HeadWord.Show(transform.position + Vector3.up * (BodyHeight + .5f), nature.word);
    }
}
