using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Switches the courier's clothes between outfits.
///
/// ParcelPanicCourier.fbx carries two sets of clothes on the same skeleton:
///   classic - the pink jacket the courier always had (Jacket, Cap, Trousers, Shoe_Uppers ...)
///   uniform - the delivery uniform, every part named "Uniform_..."
///             (made from Art/MainCharacter/main_character_v018_orange.blend by add_uniform_outfits.py)
/// "ORANGE UNIFORM" shows the uniform in its own colours. "PURPLE UNIFORM" shows the same uniform
/// recoloured with the colours from main_character_v017_uniform.blend (same shapes, 12 colours differ).
/// Parts every outfit shares (face, hair, hands, socks, t-shirt, backpack) are never touched.
///
/// To add another colour of the uniform: copy the PURPLE UNIFORM entry, give it a new name and
/// change the colours (material name -> Blender's Base Color values).
/// The chosen outfit is saved, so the game remembers it next time.
/// </summary>
public class CourierOutfits : MonoBehaviour
{
    public const string SavedOutfitKey = "ParcelPanic.Presentation.Outfit";
    private const string UniformPrefix = "Uniform_";

    private sealed class Outfit
    {
        public string Name;
        public bool UsesUniform;
        public Dictionary<string, Color> Colours;
    }

    private static readonly Outfit[] Outfits =
    {
        new Outfit { Name = "CLASSIC", UsesUniform = false },
        new Outfit { Name = "ORANGE UNIFORM", UsesUniform = true },
        new Outfit
        {
            Name = "PURPLE UNIFORM",
            UsesUniform = true,
            // from main_character_v017_uniform.blend
            Colours = new Dictionary<string, Color>
            {
                { "Jacket_Main", new Color(0.27f, 0.05f, 0.78f) },
                { "Jacket_Trim", new Color(0.84f, 0.07f, 0.32f) },
                { "Cap_Main", new Color(0.27f, 0.05f, 0.78f) },
                { "Cap_Brim", new Color(0.84f, 0.07f, 0.32f) },
                { "Cap_Strap", new Color(0.06f, 0.02f, 0.25f) },
                { "Pants_Main", new Color(0.10f, 0.03f, 0.30f) },
                { "Pants_Rib", new Color(0.07f, 0.02f, 0.22f) },
                { "Boot_Leather", new Color(0.035f, 0.035f, 0.045f) },
                { "Boot_LeatherDark", new Color(0.02f, 0.02f, 0.025f) },
                { "Boot_Sole", new Color(0.12f, 0.12f, 0.13f) },
                { "Boot_Trim", new Color(0.235f, 0.604f, 0.008f) },
                { "Boot_Accent", new Color(0.235f, 0.604f, 0.008f) }
            }
        }
    };

    private readonly List<Renderer> classicParts = new List<Renderer>();
    private readonly List<Renderer> uniformParts = new List<Renderer>();
    private readonly Dictionary<Renderer, Material[]> uniformMaterials = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<string, Material> recoloured = new Dictionary<string, Material>();

    public int Current { get; private set; }
    public string CurrentName => Outfits[Current].Name;

    private void Awake()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        HashSet<string> replacedParts = new HashSet<string>();
        foreach (Renderer part in renderers)
        {
            if (!part.name.StartsWith(UniformPrefix))
                continue;
            uniformParts.Add(part);
            uniformMaterials[part] = part.sharedMaterials;
            replacedParts.Add(part.name.Substring(UniformPrefix.Length));
        }
        // a classic part is one the uniform has its own version of (Jacket -> Uniform_Jacket)
        foreach (Renderer part in renderers)
            if (replacedParts.Contains(part.name))
                classicParts.Add(part);
        Apply(PlayerPrefs.GetInt(SavedOutfitKey, 0));
    }

    /// <summary>Puts on the next outfit, remembers it, and returns its name.</summary>
    public string Next()
    {
        Apply(Current + 1);
        PlayerPrefs.SetInt(SavedOutfitKey, Current);
        PlayerPrefs.Save();
        return CurrentName;
    }

    public void Apply(int index)
    {
        // an older model without the uniform only has the classic outfit
        if (uniformParts.Count == 0)
        {
            Current = 0;
            return;
        }
        Current = ((index % Outfits.Length) + Outfits.Length) % Outfits.Length;
        Outfit outfit = Outfits[Current];
        foreach (Renderer part in classicParts)
            part.enabled = !outfit.UsesUniform;
        foreach (Renderer part in uniformParts)
        {
            part.enabled = outfit.UsesUniform;
            Material[] original = uniformMaterials[part];
            Material[] materials = new Material[original.Length];
            for (int i = 0; i < original.Length; i++)
                materials[i] = Recolour(original[i], outfit);
            part.sharedMaterials = materials;
        }
    }

    private Material Recolour(Material original, Outfit outfit)
    {
        if (original == null || outfit.Colours == null || !outfit.Colours.TryGetValue(original.name, out Color colour))
            return original;
        string key = outfit.Name + "/" + original.name;
        if (!recoloured.TryGetValue(key, out Material copy))
        {
            copy = new Material(original) { name = original.name + " (" + outfit.Name + ")" };
            copy.color = colour;
            recoloured[key] = copy;
        }
        return copy;
    }

    private void OnDestroy()
    {
        foreach (Material material in recoloured.Values)
            Destroy(material);
    }
}
