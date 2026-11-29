using UnityEngine;

// Rastro da carta arremessada: cada verso tem o seu (CardProjectile.UpdateTrail desenha).
public enum CardTrail { Classic, Gold, Emerald, Fire, Stars, Smoke, Bubbles }

// Versos de carta (cosmético comprado na taverna): uma cor aplicada por cima do verso do baralho
// nas cartas arremessadas e na cortina entre os chefes.
public static class CardBacks
{
    public struct Back
    {
        public string name;   // inglês (o Loc traduz)
        public Color tint;
        public int cost;
        public int achievement;  // -1 = compra com fichas · >= 0 = só pela conquista (Achievements)
        public CardTrail trail;  // rastro da carta arremessada com este verso
    }

    public static readonly Back[] All =
    {
        new Back { name = "CLASSIC", tint = Color.white, cost = 0, achievement = -1, trail = CardTrail.Classic },
        new Back { name = "ROYAL GOLD", tint = new Color(1f, 0.86f, 0.45f), cost = 60, achievement = -1, trail = CardTrail.Gold },
        new Back { name = "EMERALD", tint = new Color(0.55f, 1f, 0.72f), cost = 60, achievement = -1, trail = CardTrail.Emerald },
        new Back { name = "CRIMSON", tint = new Color(1f, 0.55f, 0.55f), cost = 80, achievement = -1, trail = CardTrail.Fire },
        new Back { name = "MIDNIGHT", tint = new Color(0.62f, 0.66f, 1f), cost = 80, achievement = -1, trail = CardTrail.Stars },
        // Conquistas (27/11)
        new Back { name = "OBSIDIAN", tint = new Color(0.42f, 0.4f, 0.5f), cost = 0, achievement = Achievements.Flawless, trail = CardTrail.Smoke },
        new Back { name = "SHARK", tint = new Color(0.45f, 0.95f, 1f), cost = 0, achievement = Achievements.CardShark, trail = CardTrail.Bubbles },
    };

    // Verso em uso (o escolhido, se o jogador ainda tem; senão o clássico).
    public static Back Current
    {
        get
        {
            int i = ProgressSave.SelectedBack;
            return i >= 0 && i < All.Length && ProgressSave.BackOwned(i) ? All[i] : All[0];
        }
    }

    public static Color Tint => Current.tint;
    public static CardTrail Trail => Current.trail;

    // Debug (ponte): call CardBacks.DebugBack 3 → libera e escolhe o verso 3 (Carmesim)
    public static string DebugBack(string index)
    {
        int i = int.Parse(index);
        ProgressSave.UnlockBack(i);
        ProgressSave.SelectedBack = i;
        return "back " + All[i].name + " trail " + All[i].trail;
    }
}
