using UnityEngine;

/// <summary>The models of the tall waterfall (<see cref="HighFalls"/>), filled in by HighFallsSetup (editor). Resources/World/High Falls.</summary>
public sealed class HighFallsKit : ScriptableObject
{
    public const string ResourcePath = "World/High Falls";
    [Tooltip("Tebing So Stylized: puncak berumput, sisi batu.")]
    public Mesh[] cliffs;
    public Material cliffMaterial;
    [Tooltip("Batu lepas di kolam dan tonjolan dinding.")]
    public Mesh[] rocks;
    public Material rockMaterial;
    [Tooltip("Tekstur batu gunung pulau, supaya tebingnya sama.")]
    public Texture2D mountainRock;
    [Tooltip("Air jernih kolam (bahan danau).")]
    public Material poolMaterial;
    [Tooltip("Tanaman air: di tepi yang dangkal, dan yang mengapung.")]
    public GameObject[] shorePlants, floatingPlants;
    [Tooltip("Tirai air 18 meter; menghadap -Z.")]
    public Mesh fall;
    [Tooltip("Letak bibir air pada tirai (ruang lokal).")]
    public float fallLip;
    public Material fallMaterial;
}
