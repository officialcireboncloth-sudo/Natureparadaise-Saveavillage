using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The breakable rocks of the wild island (Pulau C): small, medium and large, where WildRockPlanner (editor) found room.
/// <see cref="Build"/> puts them into the world while playing, each as a <see cref="WorldGatherable"/> with a fixed id, so
/// a broken one stays broken in the save and comes back after about a month. Resources/World/Wild Rocks.
/// </summary>
public sealed class WildRockPlan : ScriptableObject
{
    public const string ResourcePath = "World/Wild Rocks";

    [Serializable]
    public struct Model
    {
        public Mesh mesh;
        public Material material;
        [Tooltip("Kotak model pada lebar 1 meter.")]
        public Bounds box;
    }

    [Serializable]
    public struct Rock
    {
        public string id;
        public GatherableRockSize size;
        public int model;
        public Vector3 position;
        public float yaw, width;
    }

    public List<Model> models = new();
    public List<Rock> rocks = new();

    public static void Build(Transform root)
    {
        var plan = Resources.Load<WildRockPlan>(ResourcePath);
        if (plan == null) return;
        var parent = new GameObject("Batu Pulau C").transform;
        parent.SetParent(root, false);
        foreach (Rock rock in plan.rocks) if (!HighFalls.Buried(rock.position, 3f) && !HighFalls.InPool(rock.position.x, rock.position.z)) plan.Make(rock, parent);
    }

    void Make(Rock rock, Transform parent)
    {
        Model model = models[rock.model];
        var go = new GameObject($"{ToolProgression.RockName(rock.size)} {rock.id}");
        // Set up before it wakes: a gatherable reads its kind and strength then.
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(rock.position, Quaternion.Euler(0f, rock.yaw, 0f));
        // The base goes a little into the ground.
        float sink = model.box.size.y * rock.width * .1f;
        var look = new GameObject("Model").transform;
        look.SetParent(go.transform, false);
        look.localScale = Vector3.one * rock.width;
        look.localPosition = new Vector3(-model.box.center.x, -model.box.min.y, -model.box.center.z) * rock.width + Vector3.down * sink;
        look.gameObject.AddComponent<MeshFilter>().sharedMesh = model.mesh;
        var renderer = look.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = model.material;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        if (PhoneView.Active && rock.size == GatherableRockSize.Small) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var group = look.gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(PhoneView.Active ? .025f : .012f, new Renderer[] { renderer }) });
        group.RecalculateBounds();

        var body = go.AddComponent<BoxCollider>();
        Vector3 size = model.box.size * rock.width;
        body.size = new Vector3(size.x * .82f, size.y - sink, size.z * .82f);
        body.center = Vector3.up * (body.size.y * .5f);
        WorldGatherable.CreateRock(go, "pulau-c-batu:" + rock.id, rock.size, look, size.y + .35f);
        go.SetActive(true);
    }
}
