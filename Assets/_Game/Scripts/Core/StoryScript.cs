using System;
using System.Collections.Generic;
using UnityEngine;

// Roteiro EDITÁVEL dos diálogos da história (asset Data/StoryScript.asset).
// Abra o asset no Inspector, ache a cena pelo id (ex.: "boss1_intro") e mude o texto direto.
// O jogo usa este asset primeiro; se uma cena não estiver aqui (ou estiver sem falas),
// cai no texto original escrito no código (StoryLines).
// Menu "Draw the Odds/Story/Export Dialogs To Asset" cria o asset com todas as cenas atuais
// (só adiciona as que faltam: o que você já editou não é apagado).
[CreateAssetMenu(menuName = "Draw the Odds/Story Script", fileName = "StoryScript")]
public class StoryScript : ScriptableObject
{
    [Serializable]
    public class Line
    {
        [Tooltip("Quem fala: vazio = narrador · joker · jack · queen · king · ace · jack_0..jack_3 (Valete de ♣ ♠ ♥ ♦)")]
        public string speaker;
        [TextArea(2, 4)] public string english;
        [TextArea(2, 4)] public string portuguese;
        [TextArea(2, 4)] public string spanish;
        [TextArea(2, 4)] public string french;
        [TextArea(2, 4)] public string german;
        [TextArea(2, 4)] public string italian;

        // Texto no idioma atual (vazio = usa o inglês).
        public string Text
        {
            get
            {
                string t = Loc.Pick(english, portuguese, spanish, french, german, italian);
                return string.IsNullOrEmpty(t) ? english : t;
            }
        }
    }

    [Serializable]
    public class Scene
    {
        [Tooltip("Id da cena (não mude): intro, tutorial_intro, boss0_intro, twins_defeat, ...")]
        public string id;
        public List<Line> lines = new List<Line>();
    }

    public List<Scene> scenes = new List<Scene>();

    public Scene Find(string id)
    {
        foreach (var s in scenes) if (s != null && s.id == id) return s;
        return null;
    }
}
