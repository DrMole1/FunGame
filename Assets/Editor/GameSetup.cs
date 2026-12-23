using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Prépare le projet pour le GDD V0.1 : matériaux de base (Resources), import des modèles Meshy
// (Resources/Art) et nettoyage de la scène (le Hub et le labyrinthe sont générés au lancement).
public static class GameSetup
{
    const string MaterialsDir = "Assets/Resources/Materials";
    const string ArtDir = "Assets/Resources/Art";
    const string DecorDir = ArtDir + "/Decor";

    [MenuItem("FunGame/Configurer le jeu")]
    public static void Setup()
    {
        CreateMaterials();
        CreateFonts();
        CreateSounds();
        ImportArt();
        ImportDecor();
        IconRenderer.Generate();
        SetupScene();
        AssetDatabase.SaveAssets();
        Debug.Log("FunGame configuré.");
    }

    // V0.6.1 : police du titre, sons des glyphes et de la Cloche, modèles Meshy (bornes d'arcade, lots, porte blindée) et
    // icônes d'inventaire, sans reconfigurer la scène.
    [MenuItem("FunGame/Installer la V0.6.1")]
    public static void SetupV061()
    {
        CreateFonts();
        CreateSounds();
        ImportArt();
        IconRenderer.Generate();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.6.1 installée.");
    }

    static void CreateMaterials()
    {
        EnsureFolder(MaterialsDir);
        CreateMaterial("Lit", "Standard", null);
        CreateMaterial("LitEmissive", "Standard", m =>
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });
        CreateMaterial("Unlit", "Unlit/Color", null);
        CreateMaterial("Outline", "FunGame/Outline", null);
        CreateMaterial("Text3D", "FunGame/Text3D", null);
        CreateMaterial("InfestedWall", "FunGame/InfestedWall", null);
        CreateMaterial("LaserBeam", "FunGame/LaserBeam", null);
        CreateMaterial("Spark", "FunGame/Spark", null);
        CreateMaterial("DustyLimb", "FunGame/DustyLimb", m => m.enableInstancing = true);
        CreateMaterial("Ectoplasm", "FunGame/Ectoplasm", null);
        CreateMaterial("GhostAura", "FunGame/GhostAura", null);
        CreateMaterial("BeaconHalo", "FunGame/BeaconHalo", m => m.enableInstancing = true);
        CreateMaterial("EnergyBeam", "FunGame/EnergyBeam", null);
        CreateMaterial("Glow", "FunGame/Glow", null);
        CreateMaterial("Translucent", "FunGame/Translucent", null);
        CreateMaterial("ChalkLine", "FunGame/ChalkLine", null);
        CreateMaterial("ChalkUI", "FunGame/ChalkUI", null);
        CreateMaterial("LoadingTv", "FunGame/LoadingTv", null);
        CreateMaterial("Cable", "FunGame/Cable", null);
        CreateMaterial("NeonGlow", "FunGame/NeonGlow", m => m.enableInstancing = true);
        CreateMaterial("Explosion", "FunGame/Explosion", null);
        CreateMaterial("FilmGrain", "FunGame/FilmGrain", null);
        // V0.9.2 (GDD 3.7) : pupilles et miasme des yeux selon la sérénité du joueur.
        CreateMaterial("SlimePupil", "FunGame/SlimePupil", m => m.enableInstancing = true);
        CreateMaterial("Miasma", "FunGame/Miasma", m => m.enableInstancing = true);

        // Sol du chapiteau : terre gravillonnée (texture 4K réduite pour le build WebGL).
        const string groundPath = "Assets/Materials/Basemap/zGround022_4K-PNG_Color.png";
        var groundImporter = (TextureImporter)AssetImporter.GetAtPath(groundPath);
        if (groundImporter != null && groundImporter.maxTextureSize != 1024)
        {
            groundImporter.maxTextureSize = 1024;
            groundImporter.SaveAndReimport();
        }
        var ground = AssetDatabase.LoadAssetAtPath<Texture2D>(groundPath);
        if (ground == null) Debug.LogError("Texture de sol introuvable : " + groundPath);
        CreateMaterial("HubFloor", "Standard", m =>
        {
            m.mainTexture = ground;
            // V0.7.13 (Note 03) : gravier un peu plus foncé, couleur de rocaille.
            m.color = new Color(0.8f, 0.75f, 0.69f);
            m.SetFloat("_Glossiness", 0.08f);
            m.SetFloat("_Metallic", 0f);
        });
    }

    // Sons enregistrés de Assets/Sounds et clé du son synthétisé qu'ils remplacent (voir SoundBank) : tableau du
    // chapitre 12 du GDD (Sound Design). Ces fichiers sont déjà égalisés : ne pas les remplacer par des sons synthétisés.
    static readonly (string key, string path)[] RecordedSounds =
    {
        ("bark", "Assets/Sounds/Aboyer.wav"),
        ("dame_attack", "Assets/Sounds/Dame_Attaque.wav"),
        ("dame_kill", "Assets/Sounds/Dame_Tuer.wav"),
        ("dame_scream", "Assets/Sounds/Dame_Cri.wav"),
        ("death", "Assets/Sounds/Perso_Mort.wav"),
        ("tour_charge", "Assets/Sounds/Tour_Charge.wav"),
        ("tour_channel", "Assets/Sounds/Tour_Canalisation.wav"),
        ("tour_kill", "Assets/Sounds/Tour_Tuer.wav"),
        ("fou_alert", "Assets/Sounds/Fou_Alerte.wav"),
        ("fou_attack", "Assets/Sounds/Fou_TP.wav"),
        ("fou_kill", "Assets/Sounds/Fou_Tuer.wav"),
        ("roi_laugh", "Assets/Sounds/Roi_Rire.wav"),
        ("roi_flash", "Assets/Sounds/Roi_Flash.wav"),
        ("roi_chain", "Assets/Sounds/Roi_Chaine.wav"),
        ("roi_kill", "Assets/Sounds/Roi_Tuer.wav"),
        // V0.4.9
        ("dame_step", "Assets/Sounds/Dame_Deplacement.wav"),
        ("dame_wail", "Assets/Sounds/Dame_Cri2.wav"),
        ("tour_alert", "Assets/Sounds/Tour_Alerte.wav"),
        ("tour_breath", "Assets/Sounds/Tour_Respiration.wav"),
        ("roi_slash", "Assets/Sounds/Roi_Epee.wav"),
        ("roi_ambience", "Assets/Sounds/Roi_Autour.wav"),
        ("skin", "Assets/Sounds/Changer_Skin.wav"),
        ("laser_hit", "Assets/Sounds/Laser_Degat.wav"),
        ("pion_cry", "Assets/Sounds/Pion_Alerte.wav"),
        ("pion_attack", "Assets/Sounds/Pion_Attaque.wav"),
        ("spider_attack", "Assets/Sounds/Araignee_Attaque.wav"),
        ("spider_kill", "Assets/Sounds/Araignee_Tuer.wav"),
        ("cavalier_gallop", "Assets/Sounds/Cavalier_Deplacement.wav"),
        ("cavalier_alert", "Assets/Sounds/Cavalier_Alerte.wav"),
        ("cavalier_terror", "Assets/Sounds/Cavalier_Immobilise.wav"),
        ("cavalier_kill", "Assets/Sounds/Cavalier_Tuer.wav"),
        // V0.6.11 : pause du Cavalier (coup de masse au sol), recharge du Téléporteur Inversé terminée, Cauchemars de la manche.
        ("cavalier_stomp", "Assets/Sounds/Cavalier_Pause.wav"),
        ("teleporter_ready", "Assets/Sounds/Teleporteur_Pret.wav"),
        ("round_spawn", "Assets/Sounds/Spawn_Manche.wav"),
        // V0.7.2 : statue de Pavlov à moins de 10 m, première entrée dans le labyrinthe, ouverture d'une porte neutre ou
        // d'acquisition (joués à 50 % du volume, non spatialisés, pour ce joueur seulement).
        ("ambience_statue", "Assets/Sounds/Ambiance_Statue.wav"),
        ("ambience_entrance", "Assets/Sounds/Ambiance_Entree.wav"),
        ("ambience_opening", "Assets/Sounds/Ambiance_Ouverture.wav"),
        // V0.4.11 : battement des pulsations cardiaques (un « poum-poum » par pulsation).
        ("heart_thump", "Assets/Sounds/Battement_Coeur.wav"),
        // Musique du chapiteau, en boucle.
        ("hub_music", "Assets/Sounds/Musique_Hub.wav"),
        // V0.7.15 (14) : musiques d'ambiance des environnements, en boucle.
        ("music_echiquier", "Assets/Sounds/Ambiance_Echiquier.wav"),
        ("music_chateau", "Assets/Sounds/Ambiance_Chateau.wav"),
        ("music_blockhaus", "Assets/Sounds/Ambiance_Blockhaus.wav"),
        // GDD 12 (V0.6.1) : sons des glyphes (V0.7.9 : en boucle pendant l'ordre de tout glyphe actionné).
        ("glyph_sit", "Assets/Sounds/Glyphe01.wav"),
        ("glyph_kennel", "Assets/Sounds/Glyphe02.wav"),
        ("glyph_bark", "Assets/Sounds/Glyphe03.wav"),
        // Cloche : La Cloche qui obnubile (aigu), la Cloche Décorative posée, la Tête de Cloche qui frappe sa tête (grave).
        ("cloche_ring", "Assets/Sounds/Cloche.wav"),
        ("bell_deco", "Assets/Sounds/Cloche.wav"),
        ("tete_bell", "Assets/Sounds/Cloche.wav"),
        // V0.6.9 : mise à mort et obnubilation par la Tête de Cloche, fermeture éclair de fin de chargement.
        ("tete_kill", "Assets/Sounds/TeteDeCloche_Tuer.wav"),
        ("tete_vue", "Assets/Sounds/TeteDeCloche_Vue.wav"),
        ("zipper", "Assets/Sounds/Zip.wav"),
        // V0.7.9 : plus d'ordres vocaux des glyphes (une icône de l'ordre s'affiche à l'écran).
        // V0.7.23 : Jeton Noir (objet cassé, déplacement en boucle, dégâts).
        ("jeton_break", "Assets/Sounds/JetonNoir_Casser.wav"),
        ("jeton_move", "Assets/Sounds/JetonNoir_Deplacement.wav"),
        ("jeton_hit", "Assets/Sounds/JetonNoir_Degat.wav"),
        // V0.7.24 (17.4) : enregistrement de la Cassette (S3).
        ("cassette_fr", "Assets/Sounds/Cassette_FR_UPD.wav"),
        ("cassette_en", "Assets/Sounds/Cassette_EN_UPD.wav"),
        // V0.7.25 : téléphone piégé (EE5) qui sonne, pendule des horloges du Blockhaus (tic et tac).
        ("phone_ring", "Assets/Sounds/Telephone_Sonne.wav"),
        ("pendulum", "Assets/Sounds/Pendule_Sonne.wav"),
        // V0.7.26 : explosion (Réveil, téléphone piégé ; V0.7.28 : Cloche), casier ouvert, porte fermée du Blockhaus ou porte L.I.V., sonnerie du Réveil
        // qui poursuit un joueur (boucle, remplace le son synthétisé).
        ("explosion", "Assets/Sounds/Explosion.wav"),
        ("locker_open", "Assets/Sounds/Ouvrir_Casier.wav"),
        ("door_open", "Assets/Sounds/Ouvrir_Porte.wav"),
        ("reveil_alarm", "Assets/Sounds/Reveil_Loop.wav"),
        // V0.7.28 : chaîne du Roi qui se brise (aiguë, réverbérée) et maillons qui tombent au sol (graves, au hasard).
        ("roi_chain_break", "Assets/Sounds/Chaine_Brise.wav"),
        // V0.7.29 : Pion Nerveux qui tire sur un joueur, qui sort son arme (ou la range, plus grave).
        ("shotgun", "Assets/Sounds/Shotgun.wav"),
        ("gun_draw", "Assets/Sounds/Sortir_Gun.wav"),
        // V0.7.30 : Pion Roi des Canards qui roule sur son canard à roulettes (boucle), canard volé : les Pions se rallient.
        ("pion_roll", "Assets/Sounds/Pion_Roulette.wav"),
        ("pion_rally", "Assets/Sounds/Pion_Ralliement.wav"),
        // V0.7.32 : Cloches Améliorées (ailes en boucle, saut du ressort, cloche de la Cloche de Combat).
        ("cloche_wing", "Assets/Sounds/Cloche_Aile.wav"),
        ("cloche_spring", "Assets/Sounds/Cloche_Ressort.wav"),
        ("cloche_combat", "Assets/Sounds/Cloche_Combat.wav"),
        // Coup de poing de la Cloche de Combat (à la place de Shotgun).
        ("cloche_punch", "Assets/Sounds/Cloche_Coup.wav"),
        // V0.7.33 : portrait de Pavlov qui touche le sol (Simple_Hit), Sacoche utilisée (joueur concerné seulement).
        ("simple_hit", "Assets/Sounds/Simple_Hit.wav"),
        ("sacoche", "Assets/Sounds/Sacoche.wav"),
        // V0.7.34 : Peluche Singe du Bureau L.I.V. ramassée (verre brisé, la lumière du Bureau s'éteint).
        ("verre_brise", "Assets/Sounds/Verre_Brise.wav"),
        // V0.8.2 : boulon de la boîte de Rasput retiré (barre de fer de l'ascenseur : plus grave), boîtier d'ascenseur désactivé (tous),
        // téléportation d'un ascenseur à l'autre (joueur concerné seulement).
        ("boulon", "Assets/Sounds/Boulon.wav"),
        ("ascenseur_off", "Assets/Sounds/Ascenseur_OFF.wav"),
        ("ascenseur_on", "Assets/Sounds/Ascenseur_ON.wav"),
        // V0.8.3 : début du chargement d'une partie (Intro), Baba Yaga tue un joueur (Baba_Tuer).
        ("intro", "Assets/Sounds/Intro.wav"),
        ("baba_tuer", "Assets/Sounds/Baba_Tuer.wav"),
        // V0.8.4 : appui sur un Bouton Rouge (spatialisé, entendu des joueurs présents dans ce Hub).
        ("bouton_rouge", "Assets/Sounds/BoutonRouge.wav"),
        // V0.8.5 : flèches du tableau de bord de la Control Room (spatialisé, joueurs de la Control Room ; plus grave à gauche).
        ("simple_bouton", "Assets/Sounds/Simple_Bouton.wav"),
        // V0.8.5 : ampoule suspendue au plafond qui grésille (spatialisé ; la lumière se coupe sur les pics de volume).
        ("ampoule_clignote", "Assets/Sounds/Ampoule_Clignote.wav"),
        // V0.8.6 (14) : musique jouée dans le Vestiaire, les ascenseurs, le Bureau L.I.V. et le Bureau SYM.
        ("ambiance_secret", "Assets/Sounds/Ambiance_Secret.wav"),
        // V0.8.6 (14) : dégâts de chute ; monticule ou Super Monticule creusé (remplace le son synthétisé).
        ("chute", "Assets/Sounds/Chute.wav"),
        ("dig", "Assets/Sounds/Creuser.wav"),
        // V0.8.7 (14) : repas à la gamelle (Manger, avec l'aboiement, spatialisé, entendu de tous) ; descente d'un toboggan (Toboggan,
        // en boucle jusqu'en bas, joueur concerné seulement). Ils remplacent les sons synthétisés de même clé.
        ("eat", "Assets/Sounds/Manger.wav"),
        ("slide_rub", "Assets/Sounds/Toboggan.wav"),
        // V0.8.8 (14) : mort d'un autre joueur (Chien_Mort_Lointain, vivants hors des Hubs), tir du Canon (Canon_Tir, remplace le
        // son synthétisé), boulet contre une surface (Canon_Arrive), entrée dans le Canon (Canon_Charge, joueur concerné).
        ("chien_mort_lointain", "Assets/Sounds/Chien_Mort_Lointain.wav"),
        ("cannon_fire", "Assets/Sounds/Canon_Tir.wav"),
        ("cannon_arrive", "Assets/Sounds/Canon_Arrive.wav"),
        ("cannon_charge", "Assets/Sounds/Canon_Charge.wav"),
        // V0.9.1 (14) : porte blindée qui s'ouvre (Tutoriel et Neutral Room ; spatialisé, entendu de tous, remplace le son synthétisé).
        ("zone_door", "Assets/Sounds/Porte_Blindee.wav"),
        // V0.9.2 (14) : lumières coupées au début du Couvre-Feu (Generateur_OFF, joueurs hors des Hubs, remplace le son synthétisé),
        // dégâts de faim ou de sérénité à zéro (Degat_Etat) et coup mortel de Rasput (Rasput_Tuer), joueur concerné seulement.
        ("generator_off", "Assets/Sounds/Generateur_OFF.wav"),
        ("degat_etat", "Assets/Sounds/Degat_Etat.wav"),
        ("rasput_tuer", "Assets/Sounds/Rasput_Tuer.wav"),
    };

    // V0.8.5 : sons dont le volume est relevé (GameSounds.Entry.envelope), pour caler une animation sur leurs pics.
    static readonly string[] EnvelopeSounds = { "ampoule_clignote", "roi_laugh", "dame_scream", "dame_wail", "fou_alert" };

    // Volume d'un fichier WAV (PCM 16 bits) : moyenne quadratique de chaque tranche de 1/EnvelopeRate s, ramenée de 0 à 1.
    internal static float[] WavEnvelope(string assetPath)
    {
        byte[] b;
        try { b = System.IO.File.ReadAllBytes(assetPath); }
        catch (System.Exception e) { Debug.LogError("Lecture impossible : " + assetPath + " (" + e.Message + ")"); return new float[0]; }
        int channels = 0, rate = 0, bits = 0, dataStart = -1, dataLength = 0;
        for (int p = 12; p + 8 <= b.Length;)
        {
            string id = System.Text.Encoding.ASCII.GetString(b, p, 4);
            int size = System.BitConverter.ToInt32(b, p + 4);
            if (id == "fmt ")
            {
                channels = System.BitConverter.ToInt16(b, p + 10);
                rate = System.BitConverter.ToInt32(b, p + 12);
                bits = System.BitConverter.ToInt16(b, p + 22);
            }
            else if (id == "data")
            {
                dataStart = p + 8;
                dataLength = Mathf.Min(size, b.Length - dataStart);
                break;
            }
            p += 8 + size + (size & 1);
        }
        if (dataStart < 0 || bits != 16 || channels < 1 || rate < GameSounds.EnvelopeRate)
        {
            Debug.LogError("WAV non pris en charge (PCM 16 bits attendu) : " + assetPath);
            return new float[0];
        }
        int frames = dataLength / (2 * channels), step = rate / GameSounds.EnvelopeRate;
        var env = new float[(frames + step - 1) / step];
        float peak = 0f;
        for (int s = 0; s < env.Length; s++)
        {
            double sum = 0;
            int count = 0;
            for (int f = s * step; f < Mathf.Min(frames, (s + 1) * step); f++)
                for (int c = 0; c < channels; c++)
                {
                    float v = System.BitConverter.ToInt16(b, dataStart + (f * channels + c) * 2) / 32768f;
                    sum += v * v;
                    count++;
                }
            env[s] = count > 0 ? Mathf.Sqrt((float)(sum / count)) : 0f;
            peak = Mathf.Max(peak, env[s]);
        }
        if (peak > 0f) for (int s = 0; s < env.Length; s++) env[s] /= peak;
        return env;
    }

    internal static void CreateSounds()
    {
        const string path = "Assets/Resources/GameSounds.asset";
        var sounds = AssetDatabase.LoadAssetAtPath<GameSounds>(path);
        if (sounds == null)
        {
            sounds = ScriptableObject.CreateInstance<GameSounds>();
            AssetDatabase.CreateAsset(sounds, path);
        }
        var entries = new System.Collections.Generic.List<GameSounds.Entry>();
        foreach (var (key, clipPath) in RecordedSounds)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null)
            {
                Debug.LogError("Son introuvable : " + clipPath);
                continue;
            }
            entries.Add(new GameSounds.Entry
            {
                key = key, clip = clip,
                envelope = System.Array.IndexOf(EnvelopeSounds, key) >= 0 ? WavEnvelope(clipPath) : new float[0],
            });
        }
        sounds.sounds = entries.ToArray();
        EditorUtility.SetDirty(sounds);
    }

    // Police du jeu, à l'essai (l'ancienne : Assets/Font/PUSAB___.otf).
    const string FontPath = "Assets/Font/Montserrat-ExtraBold.ttf";   // V0.7.8 : Montserrat ExtraBold (OFL) remplace Nexa Heavy
    const string TitleImagePath = "Assets/Sprite/Title.png";

    static void CreateFonts()
    {
        const string path = "Assets/Resources/GameFonts.asset";
        var fonts = AssetDatabase.LoadAssetAtPath<GameFonts>(path);
        if (fonts == null)
        {
            fonts = ScriptableObject.CreateInstance<GameFonts>();
            AssetDatabase.CreateAsset(fonts, path);
        }
        fonts.main = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (fonts.main == null) Debug.LogError("Police introuvable : " + FontPath);
        // Titre du lobby, importé en sprite.
        if (AssetImporter.GetAtPath(TitleImagePath) is TextureImporter titleImporter && (titleImporter.textureType != TextureImporterType.Sprite || !titleImporter.alphaIsTransparency))
        {
            titleImporter.textureType = TextureImporterType.Sprite;
            titleImporter.spriteImportMode = SpriteImportMode.Single;
            titleImporter.alphaIsTransparency = true;
            titleImporter.mipmapEnabled = false;
            titleImporter.SaveAndReimport();
        }
        fonts.titleImage = AssetDatabase.LoadAssetAtPath<Sprite>(TitleImagePath);
        if (fonts.titleImage == null) Debug.LogError("Image introuvable : " + TitleImagePath);
        EditorUtility.SetDirty(fonts);
    }

    static void CreateMaterial(string name, string shaderName, System.Action<Material> configure)
    {
        string path = MaterialsDir + "/" + name + ".mat";
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("Shader introuvable : " + shaderName);
            return;
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        configure?.Invoke(mat);
        EditorUtility.SetDirty(mat);
    }

    // Modèles statiques Meshy : pas d'animation, matériaux et textures extraits à côté du modèle.
    // Grands décors vus de près (entrée du chapiteau) : texture en 1024.
    // V0.7.25 : bougies (flammes repérées sur le maillage), cible humaine (bras de la cible truquée, EE3).
    static readonly string[] ReadableArt = { "Tringle", "SuperMonticule1", "SuperMonticule2", "SuperMonticule3", "SuperMonticule4", "RasputCouvercle", "PorteChapiteau", "Trampoline", "MasseCavalier", "ToitKremlin",
        "Bougie01", "Bougie02", "Bougie03", "Bougie04", "Bougie05", "Bougie06", "Bougie07", "Bougie08", "Bougie09", "Bougie10", "CibleHumaine",
        // V0.9.2 : la petite cloche du puits est retirée du maillage en jeu (WorldBuilder.PrepareWell).
        "Puit" };
    static readonly string[] LargeArt = { "EntreeChapiteau", "Rideau", "PorteBlindee", "RasputCouvercle", "PorteChapiteau", "ToitKremlin", "Rasput" };

    internal static void ImportArt()
    {
        if (!AssetDatabase.IsValidFolder(ArtDir)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ArtDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(DecorDir)) continue;
            ImportModel(path);
        }
    }

    // V0.7.26 : un seul modèle Meshy (les installeurs de version n'importent que leurs nouveaux modèles).
    internal static void ImportModel(string path)
    {
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            string name = Path.GetFileNameWithoutExtension(path);
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            string texDir = ArtDir + "/" + name + "_Textures";
            EnsureFolder(texDir);
            string texPath = texDir + "/" + name + "_BaseColor.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null) importer.ExtractTextures(texDir);
            AssetDatabase.Refresh();

            // Tous les FBX Meshy nomment leur matériau "Material.001" et leur texture "texture_0" :
            // on donne à chaque modèle sa propre texture et son propre matériau.
            string extracted = texDir + "/texture_0.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(extracted) != null && AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
                AssetDatabase.MoveAsset(extracted, texPath);
            string matPath = ArtDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            mat.color = Color.white;
            mat.SetFloat("_Glossiness", 0.25f);
            EditorUtility.SetDirty(mat);
            foreach (var source in importer.GetExternalObjectMap().Keys)
                if (source.type == typeof(Material)) importer.RemoveRemap(source);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Material.001"), mat);
            // Textures 2K de Meshy réduites : objets petits à l'écran, build WebGL léger (1024 pour les grands décors).
            // Couvercle de Rasput : dessus et dessous côte à côte (2048 x 1024).
            int texSize = name == "RasputCouvercle" ? 2048 : System.Array.IndexOf(LargeArt, name) >= 0 ? 1024 : 512;
            foreach (string texGuid in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
            {
                var texImporter = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(texGuid));
                if (texImporter.maxTextureSize == texSize) continue;
                texImporter.maxTextureSize = texSize;
                texImporter.SaveAndReimport();
            }
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            // V0.6.1 : la vitrine de la Machine à pince est découpée en jeu (maillage lisible).
            if (System.Array.IndexOf(ReadableArt, name) >= 0) importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    // Décors Meshy sans texture (membres, pièces d'échecs) : le jeu leur applique ses propres matériaux.
    static void ImportDecor()
    {
        if (!AssetDatabase.IsValidFolder(DecorDir)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { DecorDir }))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (importer.materialImportMode == ModelImporterMaterialImportMode.None && !importer.importAnimation) continue;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
    }

    static void SetupScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        foreach (string objName in new[] { "Arena", "Directional Light" })
        {
            var go = GameObject.Find(objName);
            if (go != null) Object.DestroyImmediate(go);
        }

        // Brouillard activé dans la scène pour que ses variantes de shader soient incluses dans le build.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.black;
        RenderSettings.fogDensity = 0.03f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.4f, 0.35f, 0.3f);
        RenderSettings.skybox = null;

        var player = Object.FindObjectOfType<PlayerController>(true);
        if (player != null)
        {
            player.gameObject.layer = 2;
            if (player.TryGetComponent(out Collider col) && col.sharedMaterial == null)
                col.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/Materials/NoFriction.physicMaterial");
            EditorUtility.SetDirty(player.gameObject);
        }
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            EditorUtility.SetDirty(cam);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
