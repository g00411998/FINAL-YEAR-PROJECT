using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Changes the courier's clothes.
///
/// ParcelPanicCourier.fbx has two sets of clothes on the same skeleton:
///   classic - the pink jacket the courier always had (Jacket, Cap, Trousers, Shoe_Uppers ...)
///   uniform - the delivery uniform. Every part is named "Uniform_..."
///             (made from Art/MainCharacter/main_character_v018_orange.blend by add_uniform_outfits.py)
/// "ORANGE UNIFORM" shows the uniform in its own colours. "PURPLE UNIFORM" shows the same uniform
/// with the colours from main_character_v017_uniform.blend.
/// Parts that every outfit has (face, hair, hands, socks, t-shirt, backpack) never change.
///
/// To add a new colour: copy the PURPLE UNIFORM part below, give it a new name, a price and
/// change the colours (material name -> the Base Color numbers from Blender).
///
/// Shop: each outfit has a price in coins. You get coins for each delivery and buy outfits
/// in the OUTFIT SHOP on the main menu. CLASSIC is free.
/// The game remembers your coins, the outfits you bought and the one you wear.
/// </summary>
public class CourierOutfits : MonoBehaviour
{
    public const string SavedOutfitKey = "ParcelPanic.Presentation.Outfit";
    public const string CoinsKey = "ParcelPanic.Presentation.Coins";
    public const string OwnedKey = "ParcelPanic.Presentation.OwnedOutfits";   // one bit for each outfit you bought
    private const string UniformPrefix = "Uniform_";

    private sealed class Outfit
    {
        public string Name;
        public int Price;   // in coins
        public bool UsesUniform;
        public Dictionary<string, Color> Colours;
    }

    private static readonly Outfit[] Outfits =
    {
        new Outfit { Name = "CLASSIC", Price = 0, UsesUniform = false },
        new Outfit { Name = "ORANGE UNIFORM", Price = 100, UsesUniform = true },
        new Outfit
        {
            Name = "PURPLE UNIFORM",
            Price = 200,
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
    public int Count => uniformParts.Count == 0 ? 1 : Outfits.Length;   // an older model only has CLASSIC
    public string NameOf(int index) => Outfits[index].Name;
    public int PriceOf(int index) => Outfits[index].Price;
    public bool Owns(int index) => Outfits[index].Price == 0 || (PlayerPrefs.GetInt(OwnedKey, 0) & (1 << index)) != 0;

    public static int Coins => PlayerPrefs.GetInt(CoinsKey, 0);

    public static void AddCoins(int amount)
    {
        PlayerPrefs.SetInt(CoinsKey, Mathf.Max(0, Coins + amount));
        PlayerPrefs.Save();
    }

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
        // a classic part is one that has a uniform version (Jacket -> Uniform_Jacket)
        foreach (Renderer part in renderers)
            if (replacedParts.Contains(part.name))
                classicParts.Add(part);
        int saved = PlayerPrefs.GetInt(SavedOutfitKey, 0);
        Apply(saved >= 0 && saved < Count && Owns(saved) ? saved : 0);
    }

    /// <summary>Buys an outfit with coins and puts it on. Returns false if you don't have enough coins.</summary>
    public bool Buy(int index)
    {
        if (!Owns(index))
        {
            if (Coins < PriceOf(index))
                return false;
            PlayerPrefs.SetInt(OwnedKey, PlayerPrefs.GetInt(OwnedKey, 0) | (1 << index));
            AddCoins(-PriceOf(index));
        }
        Wear(index);
        return true;
    }

    /// <summary>Puts on an outfit you own and remembers it.</summary>
    public void Wear(int index)
    {
        if (index < 0 || index >= Count || !Owns(index))
            return;
        Apply(index);
        PlayerPrefs.SetInt(SavedOutfitKey, Current);
        PlayerPrefs.Save();
    }

    /// <summary>Puts on the next outfit you own (C key) and returns its name.</summary>
    public string Next()
    {
        for (int step = 1; step < Count; step++)
        {
            int index = (Current + step) % Count;
            if (Owns(index))
            {
                Wear(index);
                break;
            }
        }
        return CurrentName;
    }

    private void Apply(int index)
    {
        // an older model with no uniform only has the classic outfit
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
