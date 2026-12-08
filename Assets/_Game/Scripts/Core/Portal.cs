using System;
using System.Collections;
using UnityEngine;
#if DTO_GAMEPIX
using GamePix;
#endif
#if DTO_CRAZY
using CrazyGames;
#endif

// Ponte entre o jogo e o portal onde ele está publicado. O jogo SÓ conversa com esta classe;
// cada portal entra com um "#if" (símbolo definido na build, menus "Draw the Odds/Portal/..."):
//   DTO_GAMEPIX  → GamePix
//   DTO_CRAZY    → CrazyGames
//   DTO_POKI     → Poki
//   (nenhum)     → itch.io / Windows: tudo aqui vira "não faz nada".
// Assim o resto do código nunca precisa saber em qual site está rodando.
public static class Portal
{
    public enum Kind { None, GamePix, CrazyGames, Poki }

#if DTO_GAMEPIX
    public static readonly Kind Current = Kind.GamePix;
#elif DTO_CRAZY
    public static readonly Kind Current = Kind.CrazyGames;
#elif DTO_POKI
    public static readonly Kind Current = Kind.Poki;
#else
    public static readonly Kind Current = Kind.None;
#endif

    // Nome que vai para o ranking (coluna "platform" no Supabase).
    public static string PlatformId => Current == Kind.GamePix ? "gamepix" : Current == Kind.CrazyGames ? "crazygames"
        : Current == Kind.Poki ? "poki" : Application.platform == RuntimePlatform.Android ? "android" : "itch";

    // Intervalo mínimo entre dois anúncios (segundos reais). Não é um anúncio "por tempo":
    // ele só aparece nas pausas naturais (morreu → tentar de novo, troca de chefe), e esta trava
    // impede que mortes rápidas seguidas mostrem um anúncio atrás do outro.
    // (A CrazyGames ainda limita sozinha: no máximo 1 a cada 3 minutos.)
    // A Poki PROÍBE trava própria: ela decide sozinha se o commercialBreak vira anúncio ou não,
    // e quer ser avisada de TODA oportunidade. Por isso as travas abaixo não valem para ela.
    private const float MinSecondsBetweenAds = 120f;
    // Primeiro anúncio só depois de um tempo de jogo (o jogador ainda está conhecendo o jogo).
    private const float FirstAdDelay = 90f;
    // Segurança: se o portal nunca responder, o jogo continua depois disso.
    private const float AdTimeout = 75f;

    private static float lastAdTime = float.NegativeInfinity;

    // Pedido de anúncio em andamento (o jogo fica parado e sem input).
    public static bool AdPlaying { get; private set; }
    // O anúncio já APARECEU na tela (a CrazyGames pede para tirar o som só neste momento).
    public static bool AdShowing { get; private set; }

    // O portal pausou o jogo (anúncio OU a aba ficou escondida).
    public static bool PausedByPortal
    {
        get
        {
#if DTO_GAMEPIX
            return AdPlaying || Gpx.IsGamePaused;
#else
            return AdPlaying;
#endif
        }
    }

    // O jogador tirou o som pelo botão do PRÓPRIO site (CrazyGames: Settings.muteAudio).
    // O SDK só avisa; quem obedece é o jogo (PortalRunner zera o AudioListener).
    public static bool PlatformMuted { get; private set; }

    // Som deve ficar zerado agora?
    public static bool ShouldMute => PlatformMuted || (Current == Kind.CrazyGames ? AdShowing : PausedByPortal);

    // Opção "?fakeads=1" e atalhos "?devkeys=1" só existem fora dos portais (itch / testes locais):
    // a Poki exige build sem ferramentas de debug e ninguém deve ganhar recompensa sem ver o anúncio.
    public static bool DebugUrlFlagsAllowed => Current == Kind.None;

    // ===================== Inicialização =====================
    public static bool Ready { get; private set; }
    public static event Action OnReady;

    // Chamado uma vez no começo (GameManager.Awake). A CrazyGames pede para não iniciar o SDK
    // dentro de um [RuntimeInitializeOnLoadMethod]; o Awake da cena serve.
    public static void Init()
    {
#if DTO_CRAZY
        if (Ready || !CrazySDK.IsAvailable) return;
        CrazySDK.Init(() =>
        {
            Ready = true;
            // Mute da plataforma: estado inicial + avisos quando o jogador muda no site
            PlatformMuted = CrazySDK.Game.Settings.muteAudio;
            CrazySDK.Game.AddSettingsChangeListener(settings => PlatformMuted = settings.muteAudio);
            OnReady?.Invoke();
        });
#elif DTO_POKI
        // A cena recarrega (recomeçar, menu) e chama Init de novo: o SDK da Poki só pode iniciar 1 vez.
        if (initStarted) return;
        initStarted = true;
        var sdk = PokiUnitySDK.Instance;
        sdk.sdkInitializedCallback = () =>
        {
            Ready = true;
            // gameLoadingFinished NÃO é chamado aqui: o loader da Poki (unity-2020.js) já chama sozinho
            // quando a Unity termina de carregar, e a Poki não quer o evento repetido.
            OnReady?.Invoke();
        };
        sdk.init();
#else
        Ready = Current != Kind.None;
#endif
    }

#if DTO_POKI
    private static bool initStarted;
    private static bool everPlayed; // já houve um gameplayStart nesta sessão?
#endif

#if DTO_CRAZY
    private static bool CrazyOk => Ready && CrazySDK.IsAvailable;
#endif

    // Pedidos para servidores de fora (o ranking global no Supabase). GamePix e CrazyGames permitem
    // (as regras deles proíbem SDKs, anúncios e analytics de terceiros, não um servidor próprio do jogo).
    // A Poki NÃO permite (ela bloqueia qualquer pedido externo): lá o ranking é só local.
    public static bool AllowExternalRequests => Current != Kind.Poki;

    // Anúncio entre fases também ao voltar para o menu? A CrazyGames proíbe anúncio em botões de
    // navegação (menu, opções...); lá só há anúncio entre um chefe e outro e no "recomeçar".
    // A Poki também: o commercialBreak só vale ANTES de voltar a jogar (recomeçar, próximo chefe,
    // sair da pausa), nunca de "jogo → menu".
    public static bool AdsOnNavigation => Current == Kind.GamePix;

    // Poki: "sair da pausa → voltar a jogar" e "menu → JOGAR" também são pontos de commercialBreak
    // (a Poki pede para avisar todas as oportunidades e decide sozinha a frequência).
    // GamePix/CrazyGames: não (lá ficaria anúncio demais ou em botão de navegação).
    public static bool AdsBeforeGameplay => Current == Kind.Poki;

    // ===================== Anúncio recompensado disponível? =====================
    // No itch não há anúncios: o botão de "continuar" nem aparece. Na CrazyGames o botão some se os
    // anúncios estiverem desligados (Basic Launch) ou houver adblock: nada de botão "morto".
    private static bool adsDisabled;
    public static bool RewardedAvailable
    {
        get
        {
            if (fakeAds) return true;
            if (Current == Kind.None || adsDisabled) return false;
#if DTO_CRAZY
            return CrazyOk && CrazySDK.Ad.AdblockStatus != AdblockStatus.Present;
#elif DTO_POKI
            // Com adblock a Poki nunca entrega a recompensa: o botão nem aparece (sem aviso próprio,
            // a Poki proíbe mensagens de "adblock detectado").
            return Ready && !PokiUnitySDK.Instance.adblocked && !PokiUnitySDK.Instance.isAdBlocked();
#else
            return true;
#endif
        }
    }

    // Debug (ponte do Editor): finge que existe anúncio recompensado (sempre "assistido").
    // Ex.: call Portal.DebugFakeAds on
    // Na build web dá para testar o fluxo abrindo a página com "?fakeads=1" no endereço.
    // (Lido na primeira vez que é usado: o Unity não deixa ler a URL num inicializador estático.)
    private static bool? fakeAdsFlag;
    private static bool fakeAds => fakeAdsFlag ??= DebugUrlFlagsAllowed && Application.absoluteURL != null && Application.absoluteURL.Contains("fakeads=1");
    public static string DebugFakeAds(string arg) { fakeAdsFlag = arg != "off"; return "fake ads " + fakeAds; }

    // ===================== Informações do jogador =====================
    // Idioma que o portal informa (null = o portal não diz nada → o jogo usa o padrão, inglês).
    public static Language? PreferredLanguage
    {
        get
        {
#if DTO_GAMEPIX
            return Loc.FromSystem(Gpx.CurrentLanguage) ?? Language.English;
#elif DTO_CRAZY
            if (!CrazyOk) return null;
            ReadSystemInfo();
            return Loc.FromCode(locale) ?? Language.English;
#elif DTO_POKI
            if (!Ready) return null;
            return Loc.FromCode(PokiUnitySDK.Instance.getLanguage()) ?? Language.English;
#else
            return null;
#endif
        }
    }

    // Celular/tablet segundo o portal (a CrazyGames pede para decidir os controles de toque assim,
    // e não só detectando toque).
    public static bool IsMobileDevice
    {
        get
        {
#if DTO_CRAZY
            if (!CrazyOk) return false;
            ReadSystemInfo();
            return deviceType == "mobile" || deviceType == "tablet";
#else
            return false;
#endif
        }
    }

#if DTO_CRAZY
    // Lido uma vez só: cada leitura do SystemInfo chama o JavaScript do SDK.
    private static string locale, deviceType;
    private static void ReadSystemInfo()
    {
        if (locale != null) return;
        var info = CrazySDK.User.SystemInfo;
        locale = info?.locale ?? "";
        deviceType = info?.device?.type ?? "";
    }
#endif

    // ===================== Eventos do jogo =====================
    // Jogando de verdade (luta rolando, sem pausa)? A CrazyGames quer saber quando começa e para.
    private static bool gameplayOn;

    public static void SetGameplay(bool playing)
    {
        if (playing == gameplayOn) return;
        gameplayOn = playing;
#if DTO_CRAZY
        if (!CrazyOk) { gameplayOn = false; return; }
        if (playing) CrazySDK.Game.GameplayStart();
        else CrazySDK.Game.GameplayStop();
#elif DTO_POKI
        // A Poki não aceita eventos repetidos (start→start) nem eventos durante o anúncio:
        // o "if" do começo e o PortalRunner (que manda false enquanto há anúncio) garantem isso.
        if (!Ready) { gameplayOn = false; return; }
        if (playing) { PokiUnitySDK.Instance.gameplayStart(); everPlayed = true; }
        else PokiUnitySDK.Instance.gameplayStop();
#endif
    }

    // Momentos bons e ruins. big = momento raro (vitória final): a CrazyGames só quer esses.
    public static void HappyMoment(bool big = false)
    {
#if DTO_GAMEPIX
        Gpx.Events.HappyMoment();
#elif DTO_CRAZY
        if (big && CrazyOk) CrazySDK.Game.HappyTime();
#endif
    }

    public static void SadMoment()
    {
#if DTO_GAMEPIX
        Gpx.Events.SadMoment();
#endif
    }

    // ===================== Anúncios =====================
    // Anúncio entre fases. Use com "yield return Portal.Interstitial()" numa coroutine:
    // ela só termina quando o anúncio acaba (ou falha / foi pulado pela trava de tempo).
    public static IEnumerator Interstitial()
    {
        if (!CanShowAd()) yield break;
        lastAdTime = Time.realtimeSinceStartup;

        bool done = false;
        AdPlaying = true;
        PortalRunner.Ensure();
#if DTO_GAMEPIX
        AdShowing = true;
        Gpx.Ads.InterstitialAd(() => done = true, () => done = true);
#elif DTO_CRAZY
        CrazySDK.Ad.RequestAd(CrazyAdType.Midgame, () => AdShowing = true,
            error =>
            {
                if (error != null && (error.code == "adsDisabled" || error.code == "adblock")) adsDisabled = true;
                done = true;
            },
            () => done = true);
#elif DTO_POKI
        AdShowing = true;
        PokiUnitySDK.Instance.commercialBreakCallBack = () => done = true;
        PokiUnitySDK.Instance.commercialBreak();
#else
        done = true;
#endif
        float giveUpAt = Time.realtimeSinceStartup + AdTimeout;
        while (!done && Time.realtimeSinceStartup < giveUpAt) yield return null;
        AdPlaying = AdShowing = false;
    }

    // Anúncio recompensado ("assista e continue"). onDone(true) SÓ se o anúncio foi visto até o fim;
    // falha, adblock ou desistência = false (e o jogador não ganha nada).
    public static IEnumerator Rewarded(Action<bool> onDone)
    {
        if (!RewardedAvailable || AdPlaying) { onDone?.Invoke(false); yield break; }
        bool done = false, success = false;
        AdPlaying = true;
        PortalRunner.Ensure();
        if (fakeAds) { done = true; success = true; }
#if DTO_GAMEPIX
        else
        {
            AdShowing = true;
            Gpx.Ads.RewardAd(() => { success = true; done = true; }, () => done = true);
        }
#elif DTO_CRAZY
        else
        {
            CrazySDK.Ad.RequestAd(CrazyAdType.Rewarded,
                () => AdShowing = true,
                error =>
                {
                    // Anúncios desligados (Basic Launch) ou adblock: esconde o botão daqui em diante.
                    if (error != null && (error.code == "adsDisabled" || error.code == "adblock")) adsDisabled = true;
                    done = true;
                },
                () => { success = true; done = true; });
        }
#elif DTO_POKI
        else
        {
            AdShowing = true;
            // withReward = false quando o anúncio falhou, foi pulado ou há adblock: sem recompensa.
            PokiUnitySDK.Instance.rewardedBreakCallBack = withReward => { success = withReward; done = true; };
            PokiUnitySDK.Instance.rewardedBreak();
        }
#else
        else done = true;
#endif
        float giveUpAt = Time.realtimeSinceStartup + AdTimeout;
        while (!done && Time.realtimeSinceStartup < giveUpAt) yield return null;
        AdPlaying = AdShowing = false;
        // Acabou de ver um anúncio: o próximo intervalo espera o tempo mínimo de novo.
        lastAdTime = Time.realtimeSinceStartup;
        onDone?.Invoke(success);
    }

    private static bool CanShowAd()
    {
        if (Current == Kind.None || AdPlaying) return false;
#if DTO_CRAZY
        if (!CrazyOk || adsDisabled) return false;
#elif DTO_POKI
        // Sem trava própria: a Poki decide (o SDK já termina na hora se houver adblock).
        // Só não adianta pedir antes do 1º gameplayStart da sessão (a Poki recusa).
        return Ready && everPlayed;
#endif
        float now = Time.realtimeSinceStartup;
        return now >= FirstAdDelay && now - lastAdTime >= MinSecondsBetweenAds;
    }
}
