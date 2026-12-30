using UnityEngine;

/// <summary>Three chubby little birds and three stars that circle a dizzy head. Built once in code, then reused.</summary>
[DefaultExecutionOrder(1200)]
public sealed class DizzyBirds : MonoBehaviour
{
    const int Birds = 3;
    const float Radius = .36f, Lap = 1.5f;
    static DizzyBirds instance;
    readonly Transform[] birds = new Transform[Birds], stars = new Transform[Birds];
    readonly Transform[] wings = new Transform[Birds * 2];
    Transform head, owner;
    Vector3 centre;
    float started, seconds, nextChirp;

    public static bool Visible => instance != null && instance.gameObject.activeSelf;

    public static void Show(Transform head, Transform owner, float seconds)
    {
        if (instance == null)
        {
            var go = new GameObject("Burung Pusing");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DizzyBirds>();
            instance.Make();
        }
        instance.head = head; instance.owner = owner; instance.seconds = seconds;
        instance.started = Time.time; instance.nextChirp = Time.time + .25f;
        instance.centre = instance.Above();
        instance.gameObject.SetActive(true);
        instance.LateUpdate();
    }

    public static void Hide(Transform owner)
    {
        if (instance != null && instance.owner == owner) instance.gameObject.SetActive(false);
    }

    Vector3 Above() => head != null ? head.position + Vector3.up * .4f : owner.position + Vector3.up * (PlayerDimensions.Height + .08f);

    void Make()
    {
        Material beak = LowPolyMeshBuilder.MakeMaterial("Paruh", new Color(1f, .6f, .12f)), eye = LowPolyMeshBuilder.MakeMaterial("Mata", new Color(.08f, .07f, .09f), .6f);
        Material belly = LowPolyMeshBuilder.MakeMaterial("Perut", new Color(1f, .96f, .86f)), gold = LowPolyMeshBuilder.MakeMaterial("Bintang", new Color(1f, .8f, .18f));
        gold.EnableKeyword("_EMISSION");
        gold.SetColor("_EmissionColor", new Color(.55f, .38f, .04f));
        Color[] feathers = { new(.2f, .62f, .95f), new(1f, .76f, .16f), new(.96f, .4f, .42f) };
        Mesh body = Body(), wing = Wing(), star = Star();
        for (int i = 0; i < Birds; i++)
        {
            Material feather = LowPolyMeshBuilder.MakeMaterial("Bulu", feathers[i], .1f), dark = LowPolyMeshBuilder.MakeMaterial("Sayap", feathers[i] * .8f, .1f, true);
            birds[i] = Part("Burung", transform, body, feather, belly, beak, eye);
            for (int side = 0; side < 2; side++)
            {
                Transform w = wings[i * 2 + side] = Part("Sayap", birds[i], wing, dark);
                w.localPosition = new Vector3(side == 0 ? -.05f : .05f, .025f, 0f);
                w.localScale = new Vector3(side == 0 ? -1f : 1f, 1f, 1f);
            }
            stars[i] = Part("Bintang", transform, star, gold);
        }
    }

    static Transform Part(string name, Transform parent, Mesh mesh, params Material[] materials)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // Flying along +Z: feathers, belly, beak, eyes.
    static Mesh Body()
    {
        var b = new LowPolyMeshBuilder(4);
        b.Ellipsoid(Vector3.zero, new Vector3(.062f, .06f, .08f), Quaternion.Euler(-12f, 0f, 0f), 9, 6);
        b.Ellipsoid(new Vector3(0f, .055f, .062f), Vector3.one * .05f, Quaternion.identity, 9, 6);
        b.Ellipsoid(new Vector3(0f, -.018f, .022f), new Vector3(.05f, .05f, .066f), Quaternion.identity, 8, 5, 1);
        b.Box(new Vector3(0f, .012f, -.1f), new Vector3(.05f, .012f, .075f), Quaternion.Euler(18f, 0f, 0f));
        b.Limb(new Vector3(0f, .1f, .06f), new Vector3(0f, .13f, .035f), .012f);
        Vector3 tip = new(0f, .048f, .145f);
        Vector3 up = new(0f, .066f, .105f), down = new(0f, .032f, .105f), left = new(-.018f, .049f, .105f), right = new(.018f, .049f, .105f);
        b.Triangle(up, right, tip, 2); b.Triangle(right, down, tip, 2); b.Triangle(down, left, tip, 2); b.Triangle(left, up, tip, 2);
        for (int side = -1; side <= 1; side += 2) b.Ellipsoid(new Vector3(side * .034f, .068f, .094f), Vector3.one * .0115f, Quaternion.identity, 6, 4, 3);
        return b.Build("Burung kecil");
    }

    static Mesh Wing()
    {
        var b = new LowPolyMeshBuilder(1);
        b.FlatFacing(Vector3.up);
        Vector3 front = new(0f, 0f, .042f), rear = new(0f, 0f, -.038f), far = new(.095f, .004f, -.03f), mid = new(.075f, .008f, .03f);
        b.Triangle(front, mid, rear); b.Triangle(mid, far, rear);
        return b.Build("Sayap kecil");
    }

    static Mesh Star()
    {
        var b = new LowPolyMeshBuilder(1);
        for (int face = -1; face <= 1; face += 2)
        {
            b.FlatFacing(Vector3.forward * face);
            for (int i = 0; i < 10; i++)
            {
                Vector3 P(int k) { float r = k % 2 == 0 ? .05f : .022f, a = k * Mathf.PI / 5f; return new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f); }
                b.Triangle(P(i), P(i + 1), new Vector3(0f, 0f, .016f * face));
            }
        }
        return b.Build("Bintang kecil");
    }

    void LateUpdate()
    {
        if (owner == null || !owner.gameObject.activeInHierarchy) { gameObject.SetActive(false); return; }
        float t = Time.time - started, left = seconds - t;
        if (left <= 0f) { gameObject.SetActive(false); return; }
        // They pop out of the knock, and at the end flutter up and away.
        float come = Mathf.Clamp01(t / .3f), size = come * (1f + .35f * Mathf.Sin(Mathf.PI * come)), leave = Mathf.InverseLerp(.5f, 0f, left);
        centre = Vector3.Lerp(centre, Above(), 1f - Mathf.Exp(-9f * Time.deltaTime));
        float radius = Radius * Mathf.SmoothStep(.2f, 1f, come) * (1f + 1.3f * leave * leave);
        for (int i = 0; i < Birds; i++)
        {
            float turn = t / Lap * 2f * Mathf.PI + i * 2f * Mathf.PI / Birds;
            var out_ = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            var ahead = new Vector3(-out_.z, 0f, out_.x);
            float bob = Mathf.Sin(t * 7f + i * 2.1f);
            birds[i].SetPositionAndRotation(centre + out_ * radius + Vector3.up * (.035f * bob + .5f * leave * leave), Quaternion.LookRotation(ahead + Vector3.up * (.18f * Mathf.Cos(t * 7f + i * 2.1f)), Vector3.up - out_ * .35f));
            birds[i].localScale = Vector3.one * (size * 1.15f * (1f - leave * leave));
            float flap = Mathf.Sin(t * 38f + i) * 52f + 12f;
            wings[i * 2].localRotation = Quaternion.Euler(0f, 0f, -flap);
            wings[i * 2 + 1].localRotation = Quaternion.Euler(0f, 0f, flap);
            float between = turn + Mathf.PI / Birds;
            stars[i].SetPositionAndRotation(centre + new Vector3(Mathf.Cos(between), 0f, Mathf.Sin(between)) * (radius * .95f) - Vector3.up * (.03f * bob), Quaternion.Euler(0f, t * 260f + i * 40f, 14f * bob));
            stars[i].localScale = Vector3.one * (size * 1.7f * (1f - leave));
        }
        if (Time.time >= nextChirp && left > .4f)
        {
            nextChirp = Time.time + Random.Range(.28f, .5f);
            HuntSounds.Play(HuntSounds.Kind.Chirp, centre, .2f, Random.Range(.9f, 1.25f));
        }
    }
}
