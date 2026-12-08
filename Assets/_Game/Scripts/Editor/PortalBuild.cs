#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

// Builds para portais de jogos web: GamePix e CrazyGames.
//
// Por que existe uma "chave" de portal?
// O plugin da GamePix tem uma biblioteca nativa (libunity-gpx.a) que entra em TODA build WebGL e
// um script que liga sozinho ao abrir o jogo. Na build do itch (ou Poki / CrazyGames no futuro) isso
// não pode existir. Então o plugin só compila com o símbolo DTO_GAMEPIX (asmdefs do plugin têm
// "defineConstraints") e a .a só vai para a build WebGL com a chave ligada.
//
// Passo a passo (menus):
//   1. Draw the Odds/Portal/GamePix     → liga a chave (o Unity recompila; espere terminar)
//   2. Draw the Odds/Build GamePix      → gera Builds/GamePix/<...>.gpx (é o único arquivo que se envia)
//   3. Draw the Odds/Portal/itch (no SDK) → desliga a chave (volta ao normal para as builds do itch)
//
// CrazyGames: mesma ideia com DTO_CRAZY (o SDK em Assets/CrazySDK só compila com ela; o .jslib tem
// "defineConstraints: DTO_CRAZY" no .meta).
//   1. Draw the Odds/Portal/CrazyGames  2. Draw the Odds/Build CrazyGames  → Builds/CrazyGamesRelease
//      (enviar TODOS os arquivos dessa pasta)  3. Draw the Odds/Portal/itch (no SDK)
//
// Poki: DTO_POKI (Assets/PokiSDK: PokiUnitySDK.cs com "#if DTO_POKI" e o .jslib com defineConstraints).
//   1. Draw the Odds/Portal/Poki  2. Draw the Odds/Build Poki → Builds/Poki (+ zip Builds/DrawTheOdds_Poki.zip)
//      (arrastar a pasta/zip no Poki Inspector ou enviar pelo Poki for Developers)  3. Portal/itch (no SDK)
//
// Sem o Editor aberto (modo batch), ver PortalBatch no fim deste arquivo.
public static class PortalBuild
{
    private const string GamePixDefine = "DTO_GAMEPIX";
    private const string CrazyDefine = "DTO_CRAZY";
    private const string PokiDefine = "DTO_POKI";
    public const string PokiOutput = "Builds/Poki";
    public const string CrazyOutput = "Builds/CrazyGamesRelease"; // pasta fixa do builder da CrazyGames
    private const string GamePixNativeLib = "Assets/Plugins/GamePix/impl/libunity-gpx.a";
    public const string GamePixOutput = "Builds/GamePix";

    private static bool HasDefine(string d) =>
        PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL).Split(';').Contains(d);

    public static bool IsGamePixActive => HasDefine(GamePixDefine);
    public static bool IsCrazyActive => HasDefine(CrazyDefine);
    public static bool IsPokiActive => HasDefine(PokiDefine);
    public static bool AnyPortalActive => IsGamePixActive || IsCrazyActive || IsPokiActive;

    [MenuItem("Draw the Odds/Portal/GamePix")]
    public static string UseGamePix() => SetPortal(GamePixDefine);

    [MenuItem("Draw the Odds/Portal/CrazyGames")]
    public static string UseCrazy() => SetPortal(CrazyDefine);

    [MenuItem("Draw the Odds/Portal/Poki")]
    public static string UsePoki() => SetPortal(PokiDefine);

    [MenuItem("Draw the Odds/Portal/itch (no SDK)")]
    public static string UseItch() => SetPortal(null);

    // Build Profiles (Unity 6) têm configurações próprias do Player. Se um estiver ativo, os defines e
    // ajustes vão para ELE, mas o plugin da GamePix desativa o profile antes de compilar (e a build sairia
    // sem o SDK). Por isso as builds de portal sempre usam as configurações globais: sem profile ativo.
    private static void DeactivateBuildProfile()
    {
        var active = BuildProfile.GetActiveBuildProfile();
        if (active == null) return;
        Debug.Log("[Portal] Build Profile '" + active.name + "' deactivated (portal builds use the global Player Settings)");
        BuildProfile.SetActiveBuildProfile(null);
    }

    // Mostra no Console as configurações que importam (para conferir se tudo voltou ao normal).
    [MenuItem("Draw the Odds/Portal/Log Settings")]
    public static string LogSettings()
    {
        var p = BuildProfile.GetActiveBuildProfile();
        string s = $"profile={(p != null ? p.name : "none")} defines={PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL)} " +
                   $"template={PlayerSettings.WebGL.template} web={PlayerSettings.defaultWebScreenWidth}x{PlayerSettings.defaultWebScreenHeight} " +
                   $"runInBg={PlayerSettings.runInBackground} il2cpp={PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL)} " +
                   $"strip={PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL)} wasm2023={PlayerSettings.WebGL.wasm2023} " +
                   $"compression={PlayerSettings.WebGL.compressionFormat} company={PlayerSettings.companyName}";
        Debug.Log("[Portal] " + s);
        return s;
    }

    // Liga UM portal (define) ou nenhum (null). Os portais nunca ficam ligados juntos.
    private static string SetPortal(string define)
    {
        bool on = define == GamePixDefine;
        DeactivateBuildProfile();
        // A chave vale para o alvo WebGL; o Editor precisa estar nele para compilar com ela.
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

        var defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL)
            .Split(';').Where(d => d.Length > 0 && d != GamePixDefine && d != CrazyDefine && d != PokiDefine).ToList();
        if (define != null) defines.Add(define);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.WebGL, string.Join(";", defines));

        // Biblioteca nativa do plugin: só entra na build WebGL com a chave ligada.
        if (AssetImporter.GetAtPath(GamePixNativeLib) is PluginImporter lib)
        {
            lib.SetCompatibleWithAnyPlatform(false);
            lib.SetCompatibleWithEditor(false);
            lib.SetCompatibleWithPlatform(BuildTarget.WebGL, on);
            lib.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        string msg = "[Portal] " + (define ?? "itch (no SDK)") + " - recompiling";
        Debug.Log(msg);
        return msg;
    }

#if DTO_CRAZY
    // Build da CrazyGames pelo builder oficial do SDK (release comprimida, template CrazyGames, versões
    // extras para celular: texturas ASTC e memória limitada). Ele mesmo guarda e restaura as configurações.
    [MenuItem("Draw the Odds/Build CrazyGames")]
    public static string BuildCrazyGames()
    {
        if (!IsCrazyActive) return "CrazyGames is OFF: use Draw the Odds/Portal/CrazyGames first";
        DeactivateBuildProfile();
        string company = PlayerSettings.companyName;
        PlayerSettings.companyName = "Janta Games";
        EditorPrefs.SetBool("CGBuildSupportsMobile", true); // o jogo tem controles de toque
        // A CrazyGames recusa ".unityweb" (= "Decompression fallback" ligado, que a build do itch usa).
        // O servidor deles manda Content-Encoding: br, então o fallback fica desligado nesta build.
        bool fallback = PlayerSettings.WebGL.decompressionFallback;
        PlayerSettings.WebGL.decompressionFallback = false;
        if (Directory.Exists(CrazyOutput)) Directory.Delete(CrazyOutput, true); // sem sobras da build anterior

        // Download inicial ≤ 20 MB (exigência da home do celular na CrazyGames): as músicas de luta saem
        // do .data e viram pacotes baixados depois do gameplayStart; o pós-processamento (a câmera não usa)
        // sai do renderer. Os dois arquivos são copiados antes e voltam como estavam no fim.
        string configText = File.ReadAllText(ConfigPath);
        string rendererText = File.ReadAllText(Renderer2DPath);
        string bundleDir = null;
        try
        {
            bundleDir = DeferBattleMusic();
            StripPostProcessData();
            new CrazyGames.Builder().DoReleaseBuild(new CrazyGames.AdditionalBuildOptions { supportsMobile = true });
        }
        finally
        {
            PlayerSettings.companyName = company;
            PlayerSettings.WebGL.decompressionFallback = fallback;
            AssetDatabase.SaveAssets();
            File.WriteAllText(ConfigPath, configText);
            File.WriteAllText(Renderer2DPath, rendererText);
            AssetDatabase.ImportAsset(ConfigPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(Renderer2DPath, ImportAssetOptions.ForceUpdate);
        }
        // Os pacotes de música vão junto com a build: <pasta>/StreamingAssets/Music/...
        if (bundleDir != null && File.Exists(Path.Combine(CrazyOutput, "index.html")))
        {
            string dest = Path.Combine(CrazyOutput, "StreamingAssets", StreamedMusic.Folder);
            Directory.CreateDirectory(dest);
            foreach (string f in Directory.GetFiles(bundleDir))
                if (Path.GetExtension(f) == "" && Path.GetFileName(f) != Path.GetFileName(bundleDir))
                    File.Copy(f, Path.Combine(dest, Path.GetFileName(f)), true);
        }
        bool ok = File.Exists(Path.Combine(CrazyOutput, "index.html"))
                  && Directory.GetFiles(CrazyOutput, "*.unityweb", SearchOption.AllDirectories).Length == 0;
        long bytes = ok ? Directory.GetFiles(CrazyOutput, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;
        int files = ok ? Directory.GetFiles(CrazyOutput, "*", SearchOption.AllDirectories).Length : 0;
        string result = ok ? $"Succeeded {CrazyOutput} files={files} size={bytes / 1024 / 1024}MB" : "Failed (see Console)";
        Debug.Log("[Build CrazyGames] " + result);
        return result;
    }

    private const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";
    private const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";
    private const string MusicBundleDir = "Library/CrazyMusicBundles"; // fora de Assets: não entra em outras builds

    // Gera um AssetBundle por música de luta (intro + loop juntos, na ordem dos chefes) e troca, no
    // GameConfig, os clipes pelos nomes. A música do menu/tutorial fica no download inicial (toca antes
    // do gameplayStart). Devolve a pasta dos pacotes (ou null se não havia nada a tirar).
    private static string DeferBattleMusic()
    {
        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        var keep = new[] { config.MenuMusicIntro, config.MenuMusic };
        var pairs = new System.Collections.Generic.List<(AudioClip intro, AudioClip loop)>();
        var bosses = config.EditorBosses.Concat(new[] { config.SecretBoss, config.TutorialBoss });
        foreach (var b in bosses) pairs.Add((b.RawMusicIntro, b.RawMusicLoop));
        pairs.Add((null, config.RawGameMusic));

        var builds = new System.Collections.Generic.List<AssetBundleBuild>();
        var names = new System.Collections.Generic.List<string>();
        var seen = new System.Collections.Generic.HashSet<AudioClip>();
        foreach (var (intro, loop) in pairs)
        {
            var clips = new[] { intro, loop }.Where(c => c != null && !keep.Contains(c) && seen.Add(c)).ToArray();
            if (clips.Length == 0) continue;
            string bundle = "music_" + (loop != null ? loop.name : clips[0].name).ToLowerInvariant();
            builds.Add(new AssetBundleBuild { assetBundleName = bundle, assetNames = clips.Select(AssetDatabase.GetAssetPath).ToArray() });
            names.Add(bundle);
        }
        if (builds.Count == 0) return null;

        if (Directory.Exists(MusicBundleDir)) Directory.Delete(MusicBundleDir, true);
        Directory.CreateDirectory(MusicBundleDir);
        var manifest = BuildPipeline.BuildAssetBundles(MusicBundleDir, builds.ToArray(),
            BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.WebGL);
        if (manifest == null) throw new BuildFailedException("Music AssetBundles failed");

        // O BuildAssetBundles descarrega os assets da memória: carrega o GameConfig de novo.
        config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        config.DeferMusic(names);
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        Debug.Log("[Build CrazyGames] Deferred music bundles: " + string.Join(", ", names));
        return MusicBundleDir;
    }

    // O Renderer 2D aponta para o PostProcessData da URP, que leva texturas de film grain, SMAA e os
    // shaders de pós-processamento para a build. A câmera do jogo não usa pós-processamento.
    private static void StripPostProcessData()
    {
        var renderer = AssetDatabase.LoadMainAssetAtPath(Renderer2DPath);
        if (renderer == null) return;
        var so = new SerializedObject(renderer);
        var prop = so.FindProperty("m_PostProcessData");
        if (prop == null) return;
        prop.objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
    }
#endif

#if DTO_POKI
    // Build da Poki: template oficial "poki-template" (a Poki gera o index.html dela a partir do
    // index.json; o loader e o SDK vêm do CDN deles). Configurações recomendadas pela Poki para Unity:
    // compressão DESLIGADA (o CDN deles comprime), nomes com hash, cache de dados, só exceções
    // explícitas, código da engine enxuto e SEM a tela "Made with Unity" (a Poki proíbe splash/branding).
    [MenuItem("Draw the Odds/Build Poki")]
    public static string BuildPoki()
    {
        if (!IsPokiActive) return "Poki is OFF: use Draw the Odds/Portal/Poki first";
        DeactivateBuildProfile();
        var saved = new SettingsSnapshot();
        string result;
        try
        {
            PlayerSettings.WebGL.template = "PROJECT:poki-template";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.defaultWebScreenWidth = 960; // 16:9, como a Poki pede
            PlayerSettings.defaultWebScreenHeight = 540;
            PlayerSettings.companyName = "Janta Games";
            EditorUserBuildSettings.development = false;
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL, Il2CppCompilerConfiguration.Master);

            if (Directory.Exists(PokiOutput)) Directory.Delete(PokiOutput, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = PokiOutput,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded
                      && File.Exists(Path.Combine(PokiOutput, "index.html"));
            long bytes = ok ? Directory.GetFiles(PokiOutput, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;
            result = ok ? $"Succeeded {PokiOutput} size={bytes / 1024 / 1024}MB time={report.summary.totalTime}"
                        : $"Failed errors={report.summary.totalErrors} (see Console)";
        }
        finally
        {
            saved.Restore();
        }
        Debug.Log("[Build Poki] " + result);
        return result;
    }
#endif

#if DTO_GAMEPIX
    // Build da GamePix pelo plugin oficial. O plugin muda várias configurações do projeto (template,
    // compressão, memória...). Guardamos tudo antes e devolvemos depois, para a build do itch continuar igual.
    [MenuItem("Draw the Odds/Build GamePix")]
    public static string BuildGamePix()
    {
        if (!IsGamePixActive) return "GamePix is OFF: use Draw the Odds/Portal/GamePix first";

        DeactivateBuildProfile(); // a foto tem que ser das configurações globais
        var saved = new SettingsSnapshot();
        string result;
        try
        {
            // NoOverride: as texturas já estão sem compressão (pixel art) e os sons já estão ajustados;
            // o modo padrão do plugin reimportaria TODOS os assets à toa.
            GamePix.Editor.UnityConfigurator.SetWebGLSettings(true, GamePix.Editor.AssetsCompression.NoOverride);
            // A GamePix calcula a proporção do jogo pela tela padrão: 16:9, igual à câmera do jogo.
            PlayerSettings.defaultWebScreenWidth = 960;
            PlayerSettings.defaultWebScreenHeight = 540;
            PlayerSettings.companyName = "Janta Games"; // aparece no nome do .gpx

            bool ok = GamePix.Editor.Builder.BuildArchive(GamePixOutput,
                GamePix.Editor.AssetsCompression.NoOverride, GamePix.Editor.DataFileCompression.Uncompressed, false);
            string gpx = ok ? Directory.GetFiles(GamePixOutput, "*.gpx").FirstOrDefault() : null;
            result = gpx != null
                ? $"Succeeded gpx={gpx} size={new FileInfo(gpx).Length / 1024 / 1024}MB"
                : "Failed (see Console)";
        }
        finally
        {
            saved.Restore();
        }
        Debug.Log("[Build GamePix] " + result);
        return result;
    }
#endif

#if DTO_GAMEPIX || DTO_POKI
    // Foto das configurações que o plugin da GamePix altera.
    private class SettingsSnapshot
    {
        private readonly string template = PlayerSettings.WebGL.template;
        private readonly WebGLCompressionFormat compression = PlayerSettings.WebGL.compressionFormat;
        private readonly bool fallback = PlayerSettings.WebGL.decompressionFallback;
        private readonly bool dataCaching = PlayerSettings.WebGL.dataCaching;
        private readonly WebGLExceptionSupport exceptions = PlayerSettings.WebGL.exceptionSupport;
        private readonly string emscriptenArgs = PlayerSettings.WebGL.emscriptenArgs;
        private readonly int memorySize = PlayerSettings.WebGL.memorySize;
        private readonly int initialMemory = PlayerSettings.WebGL.initialMemorySize;
        private readonly WebGLMemoryGrowthMode growthMode = PlayerSettings.WebGL.memoryGrowthMode;
        private readonly float growthStep = PlayerSettings.WebGL.geometricMemoryGrowthStep;
        private readonly int growthCap = PlayerSettings.WebGL.memoryGeometricGrowthCap;
        private readonly int maxMemory = PlayerSettings.WebGL.maximumMemorySize;
        private readonly WebGLPowerPreference power = PlayerSettings.WebGL.powerPreference;
        private readonly WebGLDebugSymbolMode symbols = PlayerSettings.WebGL.debugSymbolMode;
        private readonly bool hashNames = PlayerSettings.WebGL.nameFilesAsHashes;
        private readonly bool diagnostics = PlayerSettings.WebGL.showDiagnostics;
        private readonly bool wasm2023 = PlayerSettings.WebGL.wasm2023;
        private readonly bool wasmTable = PlayerSettings.WebGL.webAssemblyTable;
        private readonly bool bigInt = PlayerSettings.WebGL.webAssemblyBigInt;
        private readonly bool runInBackground = PlayerSettings.runInBackground;
        private readonly bool splash = PlayerSettings.SplashScreen.show;
        private readonly bool stripEngine = PlayerSettings.stripEngineCode;
        private readonly bool stripMesh = PlayerSettings.stripUnusedMeshComponents;
        private readonly bool bakeMeshes = PlayerSettings.bakeCollisionMeshes;
        private readonly bool mipStripping = PlayerSettings.mipStripping;
        private readonly int screenW = PlayerSettings.defaultWebScreenWidth;
        private readonly int screenH = PlayerSettings.defaultWebScreenHeight;
        private readonly string company = PlayerSettings.companyName;
        private readonly bool development = EditorUserBuildSettings.development;
        private readonly Il2CppCompilerConfiguration il2cpp = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL);
        private readonly ManagedStrippingLevel stripping = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL);
        private readonly Il2CppCodeGeneration codeGen = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL);
        private readonly Il2CppStacktraceInformation stacktrace = PlayerSettings.GetIl2CppStacktraceInformation(NamedBuildTarget.WebGL);

        public void Restore()
        {
            PlayerSettings.WebGL.template = template;
            PlayerSettings.WebGL.compressionFormat = compression;
            PlayerSettings.WebGL.decompressionFallback = fallback;
            PlayerSettings.WebGL.dataCaching = dataCaching;
            PlayerSettings.WebGL.exceptionSupport = exceptions;
            PlayerSettings.WebGL.emscriptenArgs = emscriptenArgs;
            PlayerSettings.WebGL.memorySize = memorySize;
            PlayerSettings.WebGL.initialMemorySize = initialMemory;
            PlayerSettings.WebGL.memoryGrowthMode = growthMode;
            PlayerSettings.WebGL.geometricMemoryGrowthStep = growthStep;
            PlayerSettings.WebGL.memoryGeometricGrowthCap = growthCap;
            PlayerSettings.WebGL.maximumMemorySize = maxMemory;
            PlayerSettings.WebGL.powerPreference = power;
            PlayerSettings.WebGL.debugSymbolMode = symbols;
            PlayerSettings.WebGL.nameFilesAsHashes = hashNames;
            PlayerSettings.WebGL.showDiagnostics = diagnostics;
            PlayerSettings.WebGL.wasm2023 = wasm2023;
            PlayerSettings.WebGL.webAssemblyTable = wasmTable;
            PlayerSettings.WebGL.webAssemblyBigInt = bigInt;
            PlayerSettings.runInBackground = runInBackground;
            PlayerSettings.SplashScreen.show = splash;
            PlayerSettings.stripEngineCode = stripEngine;
            PlayerSettings.stripUnusedMeshComponents = stripMesh;
            PlayerSettings.bakeCollisionMeshes = bakeMeshes;
            PlayerSettings.mipStripping = mipStripping;
            PlayerSettings.defaultWebScreenWidth = screenW;
            PlayerSettings.defaultWebScreenHeight = screenH;
            PlayerSettings.companyName = company;
            EditorUserBuildSettings.development = development;
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL, il2cpp);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, stripping);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, codeGen);
            PlayerSettings.SetIl2CppStacktraceInformation(NamedBuildTarget.WebGL, stacktrace);
            AssetDatabase.SaveAssets();
        }
    }
#endif
}

// Builds de portal sem abrir o Editor (modo batch). São DOIS comandos, porque a chave (define)
// precisa recompilar os scripts do Editor antes do menu de build existir:
//   Unity.exe -batchmode -quit -projectPath <proj> -buildTarget WebGL -executeMethod PortalBatch.Select -portal Poki
//   Unity.exe -batchmode -projectPath <proj> -buildTarget WebGL -executeMethod PortalBatch.Build -portal Poki
// -portal: GamePix | CrazyGames | Poki | itch (Select) — o Build fecha o Unity com código 0 (ok) ou 1.
public static class PortalBatch
{
    private static string Arg(string name)
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    public static void Select()
    {
        string p = Arg("-portal");
        string r = p == "GamePix" ? PortalBuild.UseGamePix() : p == "CrazyGames" ? PortalBuild.UseCrazy()
                 : p == "Poki" ? PortalBuild.UsePoki() : PortalBuild.UseItch();
        Debug.Log("[PortalBatch] " + r);
    }

    public static void Build()
    {
        string p = Arg("-portal");
        var m = typeof(PortalBuild).GetMethod("Build" + p);
        if (m == null)
        {
            Debug.LogError("[PortalBatch] Build" + p + " not compiled: run PortalBatch.Select -portal " + p + " first");
            EditorApplication.Exit(2);
            return;
        }
        string r = (string)m.Invoke(null, null);
        Debug.Log("[PortalBatch] " + r);
        EditorApplication.Exit(r != null && r.StartsWith("Succeeded") ? 0 : 1);
    }
}
#endif
