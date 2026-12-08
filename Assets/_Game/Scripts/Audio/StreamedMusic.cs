using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// Músicas que NÃO vêm no download inicial (build da CrazyGames). A CrazyGames só mostra o jogo na
// home do celular se o "initial download" (tudo que baixa até o gameplayStart) tiver até 20 MB, e as
// músicas de luta sozinhas pesam ~14 MB. Na build dela, o PortalBuild tira essas músicas do GameConfig,
// guarda cada par intro+loop num AssetBundle em StreamingAssets/Music e deixa só o NOME do clipe.
// Quando a primeira partida começa (depois do gameplayStart), os pacotes baixam aqui, um por vez,
// na ordem dos chefes. Até chegar, Get() devolve null e a luta fica sem música (o GameManager toca
// assim que o pacote chega). Nas outras builds a lista de pacotes é vazia e nada disso roda.
public static class StreamedMusic
{
    public const string Folder = "Music"; // dentro de StreamingAssets

    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static bool started;

    // Avisa quando um pacote termina de carregar (as músicas dele já podem tocar).
    public static event Action OnLoaded;

    // Clipe pelo nome (null se vazio ou se ainda não baixou).
    public static AudioClip Get(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        return clips.TryGetValue(clipName, out var clip) ? clip : null;
    }

    // Começa a baixar os pacotes (só na primeira chamada). "host" roda a corrotina.
    public static void Begin(MonoBehaviour host, IList<string> bundles)
    {
        if (started || host == null || bundles == null || bundles.Count == 0) return;
        started = true;
        host.StartCoroutine(Download(new List<string>(bundles)));
    }

    private static IEnumerator Download(List<string> bundles)
    {
        foreach (string bundleName in bundles)
        {
            string url = Application.streamingAssetsPath + "/" + Folder + "/" + bundleName;
            // Até 3 tentativas: a internet do celular pode falhar no meio.
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                AssetBundle bundle = null;
                using (var request = UnityWebRequestAssetBundle.GetAssetBundle(url))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                        bundle = DownloadHandlerAssetBundle.GetContent(request);
                    else
                        Debug.LogWarning($"[StreamedMusic] {bundleName} falhou ({attempt}/3): {request.error}");
                }

                if (bundle != null)
                {
                    var load = bundle.LoadAllAssetsAsync<AudioClip>();
                    yield return load;
                    var loaded = new List<AudioClip>();
                    foreach (var asset in load.allAssets)
                        if (asset is AudioClip clip) { clip.LoadAudioData(); loaded.Add(clip); }

                    // Na WebGL o navegador decodifica o áudio depois; até lá a duração do clipe é 0. Se a
                    // música tocasse antes disso, o AudioManager agendava o loop junto com a intro (a
                    // música parecia tocar duas vezes). Só libera os clipes quando estão prontos.
                    float waitStart = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - waitStart < 15f && loaded.Exists(c => !IsReady(c)))
                        yield return null;

                    foreach (var clip in loaded) clips[clip.name] = clip;
                    OnLoaded?.Invoke();
                    break;
                }
                yield return new WaitForSecondsRealtime(2f * attempt);
            }
        }
    }

    // Clipe decodificado (ou que falhou: não adianta esperar mais).
    private static bool IsReady(AudioClip clip) =>
        clip == null || clip.loadState == AudioDataLoadState.Failed
        || (clip.loadState == AudioDataLoadState.Loaded && clip.samples > 0);
}
