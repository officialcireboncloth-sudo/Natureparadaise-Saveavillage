using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Test marker: in Play mode it brings out one adult dairy cow here through the shop's normal spawn, so it has the full
/// AI (roaming, grazing wild grass, walking around obstacles) and can be milked with the Milker. The cow is kept out of
/// the save file and disappears with this marker; it has no barn, so it roams freely. Delete the marker when done.
/// </summary>
public sealed class SapiUjiLadang : MonoBehaviour
{
    [Tooltip("Susu langsung siap diperah saat muncul.")]
    [SerializeField] bool milkReady = true;

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    AnimalGrowthSystem cow;
    IList registry;

    IEnumerator Start()
    {
        // Let the save restore and the shop set up their offers first.
        yield return new WaitForSeconds(1f);
        ShopManager shop = ShopManager.AnimalService;
        if (shop == null) { Debug.LogWarning("[SAPI UJI] ShopManager hewan tidak ditemukan."); yield break; }
        AnimalShopOffer offer = shop.animalOffers.Find(o => o != null && o.animalType == AnimalType.Cow && o.growthProfile != null && o.growthProfile.variantId == "animal.cow_dairy")
                                ?? shop.animalOffers.Find(o => o != null && o.animalType == AnimalType.Cow);
        if (offer == null) { Debug.LogWarning("[SAPI UJI] Penawaran sapi tidak ada di toko."); yield break; }

        var spawn = typeof(ShopManager).GetMethod("SpawnAnimal", Any);
        cow = spawn?.Invoke(shop, new object[] { offer, transform.position, true }) as AnimalGrowthSystem;
        if (cow == null) { Debug.LogWarning("[SAPI UJI] Sapi gagal dimunculkan."); yield break; }
        cow.name = "Sapi Uji (tidak disimpan)";
        cow.transform.rotation = transform.rotation;

        // Adult, female (so she gives milk), still hungry so she goes looking for grass.
        var type = typeof(AnimalGrowthSystem);
        int adultDays = (int)type.GetProperty("AdultGrowthDays", Any).GetValue(cow);
        type.GetField("hasBeenBorn", Any).SetValue(cow, true);
        type.GetField("growthDays", Any).SetValue(cow, adultDays);
        type.GetField("ageDays", Any).SetValue(cow, adultDays);
        type.GetField("ageSeasons", Any).SetValue(cow, 4);
        type.GetField("gender", Any).SetValue(cow, AnimalGender.Female);
        type.GetMethod("ApplyGrowthVisual", Any).Invoke(cow, new object[] { true });
        if (milkReady)
        {
            cow.SetProductReady(true);
            // The normal gate wants a fed, settled cow; for the test the milk is simply there.
            if (!cow.HasProductReady) type.GetField("productReady", Any)?.SetValue(cow, true);
            var controller = cow.GetComponent<AnimalController>();
            controller?.GetType().GetField("milkReady", Any)?.SetValue(controller, true);
        }
        registry = type.GetField("Registry", Any).GetValue(null) as IList;
        registry?.Remove(cow);

        // Grazing needs a barn to belong to: use a free slot if there is one, then let her out here.
        AnimalHusbandrySystem.Scan();
        AnimalHome home = AnimalHome.FindVacancy(AnimalType.Cow);
        var routine = cow.GetComponent<AnimalRoutine>();
        string homeNote = "tanpa Barn: hanya berkeliaran, tidak mencari rumput";
        if (home != null && routine != null && routine.Assign(home))
        {
            routine.ReleaseAt(transform.position);
            homeNote = "terdaftar di " + home.Label + (routine.IsHoused ? " (masih di dalam: malam/hujan, tekan OUT di kandang)" : ", dilepas di ladang");
        }
        StartCoroutine(Report());
        Debug.Log($"[SAPI UJI] Sapi dewasa muncul di {transform.position}; {homeNote}. Susu siap: {cow.HasProductReady}");
    }

    // Every 10 s: where the cow is and whether her model is showing, so a missing cow can be traced in the Console.
    IEnumerator Report()
    {
        var wait = new WaitForSeconds(10f);
        for (int n = 0; n < 12 && cow != null; n++)
        {
            yield return n == 0 ? new WaitForSeconds(3f) : wait;
            if (cow == null) break;
            int shown = 0, total = 0; string skin = "tidak ada";
            foreach (var r in cow.GetComponentsInChildren<Renderer>(true))
            {
                total++;
                if (r.enabled && r.gameObject.activeInHierarchy) shown++;
                if (r is SkinnedMeshRenderer s) skin = $"{s.name} aktif={s.gameObject.activeInHierarchy} nyala={s.enabled} mesh={(s.sharedMesh != null ? "ada" : "HILANG")}";
            }
            var rig = cow.GetComponentInChildren<RiggedFarmAnimal>(true);
            var routine = cow.GetComponent<AnimalRoutine>();
            Debug.Log($"[SAPI UJI] posisi {cow.transform.position}, aktif={cow.gameObject.activeInHierarchy}, renderer tampil {shown}/{total}, rig={(rig != null ? rig.IsRigged.ToString() : "tidak ada")}, kulit: {skin}, kegiatan: {routine?.Activity}, susu siap: {cow.HasProductReady}");
        }
    }

    // Kept out of the animal registry, so saves never record the test cow.
    void LateUpdate()
    {
        if (cow != null && registry != null && registry.Contains(cow)) registry.Remove(cow);
    }

    void OnDestroy()
    {
        if (cow != null) Destroy(cow.gameObject);
    }
}
