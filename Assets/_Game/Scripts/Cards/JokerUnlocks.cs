using System.Collections.Generic;
using UnityEngine;

// Como um coringa é liberado. None = compra na taverna (ou já vem liberado, se custa 0).
// Os outros são liberados JOGANDO (não se compram): aparecem na taverna com o desafio e o progresso.
public enum JokerUnlock { None, Merges, Criticals, LastHp, BeatKing }

// Coringas liberados na jogatina (28/11):
//  - (Carta Curinga, liberada com 20 fusões, foi removida em 30/11; JokerUnlock.Merges ficou sem uso)
//  - Ás no Bolso (crítico +2): 25 críticos no total;
//  - Tudo ou Nada (+1 dano, -3 vida): vencer um chefe com 1 de vida;
//  - Carta Marcada (1ª carta exata): vencer o Rei.
// Os contadores ficam salvos no PlayerPrefs. O GameManager chama Check quando um chefe cai
// (e mostra um aviso por coringa novo).
public static class JokerUnlocks
{
    private const string MergesKey = "dto_total_merges";
    private const string CritsKey = "dto_total_crits";

    public static int TotalMerges => PlayerPrefs.GetInt(MergesKey, 0);
    public static int TotalCrits => PlayerPrefs.GetInt(CritsKey, 0);

    public static void AddMerge() => PlayerPrefs.SetInt(MergesKey, TotalMerges + 1);
    public static void AddCrit() => PlayerPrefs.SetInt(CritsKey, TotalCrits + 1);

    // Progresso atual do desafio (para a taverna mostrar "12/20"). -1 = desafio sem contador.
    public static int Progress(JokerDef def) => def.unlock switch
    {
        JokerUnlock.Merges => Mathf.Min(TotalMerges, def.goal),
        JokerUnlock.Criticals => Mathf.Min(TotalCrits, def.goal),
        _ => -1,
    };

    // Texto do desafio (taverna).
    public static string Challenge(JokerDef def) => def.unlock switch
    {
        JokerUnlock.Merges => Loc.Pick($"Merge {def.goal} cards", $"Funda {def.goal} cartas", $"Fusiona {def.goal} cartas",
                                       $"Fusionne {def.goal} cartes", $"Verschmilz {def.goal} Karten", $"Fondi {def.goal} carte"),
        JokerUnlock.Criticals => Loc.Pick($"Land {def.goal} criticals", $"Acerte {def.goal} críticos", $"Consigue {def.goal} críticos",
                                          $"Réussis {def.goal} critiques", $"Lande {def.goal} kritische Treffer", $"Fai {def.goal} critici"),
        JokerUnlock.LastHp => Loc.Pick("Beat a boss with 1 HP left", "Vença um chefe com 1 de vida", "Vence a un jefe con 1 de vida",
                                       "Bats un boss avec 1 PV", "Besiege einen Boss mit 1 LP", "Batti un boss con 1 di vita"),
        JokerUnlock.BeatKing => Loc.Pick("Beat the King", "Vença o Rei", "Vence al Rey", "Bats le Roi", "Besiege den König", "Batti il Re"),
        _ => "",
    };

    // Chefe derrotado: libera os coringas cujo desafio foi cumprido (devolve só os novos).
    public static List<JokerId> Check(GameManager gm)
    {
        var news = new List<JokerId>();
        if (gm == null || gm.IsTutorial) return news;
        bool story = !GameManager.EndlessMode;
        foreach (var def in JokerCatalog.All)
        {
            if (def.unlock == JokerUnlock.None || ProgressSave.JokerOwned(def.id)) continue;
            bool ok = def.unlock switch
            {
                JokerUnlock.Merges => TotalMerges >= def.goal,
                JokerUnlock.Criticals => TotalCrits >= def.goal,
                JokerUnlock.LastHp => gm.PlayerHealth != null && gm.PlayerHealth.Current == 1,
                JokerUnlock.BeatKing => story && gm.CurrentBossData != null && gm.CurrentBossData.StoryId == "boss2",
                _ => false,
            };
            if (!ok) continue;
            ProgressSave.UnlockJoker(def.id);
            news.Add(def.id);
        }
        PlayerPrefs.Save();
        return news;
    }

    // Debug (ponte): call JokerUnlocks.DebugCounters "20 25" → preenche os contadores
    public static string DebugCounters(string arg)
    {
        var p = arg.Split(' ');
        PlayerPrefs.SetInt(MergesKey, int.Parse(p[0]));
        if (p.Length > 1) PlayerPrefs.SetInt(CritsKey, int.Parse(p[1]));
        PlayerPrefs.Save();
        return $"merges {TotalMerges} crits {TotalCrits}";
    }
}
