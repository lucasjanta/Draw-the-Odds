using UnityEditor;
using UnityEngine;

// Menu "Draw the Odds/Story/Export Dialogs To Asset": copia os diálogos escritos no código (StoryLines)
// para o asset editável Data/StoryScript.asset e liga ele no GameConfig.
// Só ADICIONA as cenas que ainda não existem no asset (o que você já editou fica como está).
// "Reset Dialogs" apaga e recria tudo a partir do código.
public static class StoryExport
{
    private const string AssetPath = "Assets/_Game/Data/StoryScript.asset";
    private const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";

    [MenuItem("Draw the Odds/Story/Export Dialogs To Asset")]
    public static void Export() => Run(false);

    [MenuItem("Draw the Odds/Story/Reset Dialogs (overwrite edits)")]
    public static void ResetAll()
    {
        if (EditorUtility.DisplayDialog("Reset dialogs", "Apagar as edições do StoryScript e voltar aos textos do código?", "Reset", "Cancel"))
            Run(true);
    }

    public static void Run(bool overwrite)
    {
        var script = AssetDatabase.LoadAssetAtPath<StoryScript>(AssetPath);
        if (script == null)
        {
            script = ScriptableObject.CreateInstance<StoryScript>();
            AssetDatabase.CreateAsset(script, AssetPath);
        }
        if (overwrite) script.scenes.Clear();

        int added = 0;
        foreach (var id in StoryLines.SceneIds)
        {
            if (script.Find(id) != null) continue;
            var scene = new StoryScript.Scene { id = id };
            // Gera a cena uma vez por idioma (Loc.Forced faz o Loc.Pick devolver aquele idioma).
            var perLang = new System.Collections.Generic.List<StoryLine>[Loc.Count];
            for (int l = 0; l < Loc.Count; l++)
            {
                Loc.Forced = (Language)l;
                perLang[l] = StoryLines.BuiltIn(id);
            }
            Loc.Forced = null;
            if (perLang[0] == null) continue;
            for (int i = 0; i < perLang[0].Count; i++)
            {
                string T(int l) => perLang[l] != null && i < perLang[l].Count ? perLang[l][i].text : "";
                scene.lines.Add(new StoryScript.Line
                {
                    speaker = perLang[0][i].portrait,
                    english = T(0), portuguese = T(1), spanish = T(2), french = T(3), german = T(4), italian = T(5),
                });
            }
            script.scenes.Add(scene);
            added++;
        }
        EditorUtility.SetDirty(script);

        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        if (config != null)
        {
            var so = new SerializedObject(config);
            so.FindProperty("storyScript").objectReferenceValue = script;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Story] {added} cenas adicionadas em {AssetPath} ({script.scenes.Count} no total)");
        Selection.activeObject = script;
    }
}
