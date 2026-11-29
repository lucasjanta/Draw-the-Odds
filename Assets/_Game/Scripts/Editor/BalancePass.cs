using UnityEditor;
using UnityEngine;

// Menu "Draw the Odds/Balance 28-11": aplica no GameConfig.asset o balanceamento pedido em 28/11
// (sem recriar a lista de chefes, então o resto do que você ajustou no Inspector fica como está).
//  - Valete de Paus (1º chefe): 12 → 16 de vida
//  - Valete-Mor ♠: mais investidas (3 das 6 faces), mais rápidas e com preparo curto
//  - Dama: 8 → 10 de vida por fase e pausas um pouco menores (os efeitos de cada naipe estão no BossController)
//  - Pacotes de carta 3–5 cartas; orbes: até 4 no mapa, intervalo 2,2–3,6 s
public static class BalancePass
{
    private const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";

    private static BossAttack A(BossAttackType t, int count, float speed) => new BossAttack(t, count, speed);

    [MenuItem("Draw the Odds/Balance 28-11")]
    public static void Apply()
    {
        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        if (config == null) { Debug.LogError("[Balance] GameConfig não encontrado"); return; }

        foreach (var b in config.EditorBosses)
        {
            switch (b.StoryId)
            {
                case "boss0":
                    b.EditorSetHp(16);
                    break;
                case "elder":
                    b.Faces(A(BossAttackType.Dash, 2, 40f), A(BossAttackType.Volley, 3, 13.5f), A(BossAttackType.Dash, 1, 44f),
                            A(BossAttackType.Rain, 4, 21f), A(BossAttackType.Dash, 3, 42f), A(BossAttackType.Jokers, 2, 19f))
                     .Windup(0.13f);
                    b.EditorSetPace(1.6f, b.MoveSpeed);
                    break;
                case "boss1":
                    b.EditorSetHp(10);
                    b.EditorSetPace(1.55f, b.MoveSpeed);
                    break;
            }
        }

        var so = new SerializedObject(config);
        so.FindProperty("minPackSize").intValue = 3;
        so.FindProperty("maxPackSize").intValue = 5;
        so.FindProperty("maxPowersOnMap").intValue = 4;
        so.FindProperty("powerSpawnInterval").vector2Value = new Vector2(2.2f, 3.6f);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        Debug.Log("[Balance] 28-11 aplicado");
    }
}
