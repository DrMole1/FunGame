using UnityEngine;

// Variables numériques du document de Game Design (V0.6.1).
public static class GameRules
{
    // Version du jeu, affichée en bas à droite du lobby.
    public const string Version = "V0.9.2";
    // Compatibilité entre joueurs (invisible) : à augmenter dès qu'un changement touche la génération du monde ou les messages réseau
    // sans changer de version. Un joueur dont la version ou ce numéro diffère de l'hôte ne peut pas rejoindre sa partie.
    public const int NetCompat = 1;
    public static string NetVersion => Version + "." + NetCompat;

    // V0.7.11 (9.1) : les Hubs sont numérotés en chiffres romains (Hub I, Hub II...).
    public static string Roman(int n)
    {
        if (n <= 0) return n.ToString();
        int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        string[] digits = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < values.Length; i++)
            while (n >= values[i]) { sb.Append(digits[i]); n -= values[i]; }
        return sb.ToString();
    }

    public const int MaxPlayers = 6;            // V0.7.5 (avant : 8)
    public const int MaxHp = 100;
    public const int MaxSerenity = 100;
    public const float HubRegenPerSecond = 5f;
    // Non précisé dans le GDD (validé en V0.4.10) : hors Couvre Feu, la sérénité remonte de 2 points par seconde
    // partout (Hub compris), pour qu'un personnage tombé à 0 ne perde pas ses PV indéfiniment.
    public const float CalmSerenityRegenPerSecond = 2f;
    // Proie d'un Cauchemar : -1 de sérénité toutes les 0,5 s (une seule fois, même poursuivie par plusieurs), et plus aucune
    // régénération tant que dure la chasse. S'ajoute à la perte du Couvre Feu.
    public const float PreySerenityInterval = 0.5f;
    public const float RoundDuration = 15f * 60f;
    public const int InventorySize = 5;
    // V0.7.31 (O20) : une Sacoche donne une 6e case au joueur qui la prend.
    public const int MaxInventorySize = 6;
    public const int LogLines = 8;
    public const float Gravity = -9.81f;
    // Chute du personnage plus rapide : +30 %, puis encore +30 % (1,3 × 1,3) ; la montée du saut est inchangée.
    public const float FallGravityMultiplier = 1.69f;
    // Saut 40 % plus court à hauteur égale : impulsion ÷ 0,6 et gravité du personnage en l'air ÷ 0,6².
    public const float JumpTimeScale = 0.6f;
    public static float AirGravityMultiplier(bool falling) =>
        (falling ? FallGravityMultiplier : 1f) / (JumpTimeScale * JumpTimeScale);

    // ---------- Chutes et blessures (chapitre 3.4, notes 05 à 07, V0.6.7) ----------

    // Dégâts au-delà de 10 m de chute, mortels à 30 m.
    public const float FallSafeHeight = 10f, FallDeadlyHeight = 30f;
    public static int FallDamage(float height) => Mathf.Clamp(Mathf.RoundToInt((height - FallSafeHeight) / (FallDeadlyHeight - FallSafeHeight) * MaxHp), 1, MaxHp);
    // À partir de 20 PV perdus, ralenti (jusqu'à 75 % pendant 4 secondes pour 99 PV), puis retour progressif à la vitesse de base.
    public const int FallSlowMinDamage = 20, FallSlowFullDamage = 99;
    public const float FallSlowMax = 0.75f, FallSlowDuration = 4f, FallSlowRecovery = 1f;
    // Traînée de sang : de 1 seconde (1 PV perdu) à 5 secondes (100 PV perdus).
    public const float BleedMin = 1f, BleedMax = 5f;
    // En dessous de 15 PV, les pulsations cardiaques sont permanentes.
    public const int LowHealthHeartbeat = 15;
    public const float LowHealthDread = 0.6f;

    // Après un /tp, le personnage de l'hôte ne prend aucun dégât et ne peut pas être immobilisé pendant 5 secondes.
    public const float TeleportInvincibility = 5f;

    // Aboiement (touche A, Note 12 du chapitre 3.1, V0.6.8) : 2 charges, chacune revient 1,2 seconde après avoir été consommée ;
    // entendu jusqu'à 50 m (décroissance douce). À 15 m ou moins d'une entité Cauchemar, il la met en chasse contre celui qui aboie.
    public const int BarkCharges = 2;
    public const float BarkRecharge = 1.2f;
    public const float BarkRange = 50f;
    public const float BarkTauntRange = 15f;

    public const float CameraMinDistance = 2f;
    public const float CameraMaxDistance = 5f;

    // Distance maximale entre le personnage et l'objet visé pour interagir.
    public const float InteractRange = 2.2f;

    public const float LaserTriggerDistance = 4f;
    public const int LaserDamage = 20;

    // ---------- Jeton Noir (GDD 8.11, V0.7.22 ; ID 11, type Piège) ----------
    public const int JetonNoirDamage = 60;   // V0.7.27 : 60 (avant : 50)
    public const float JetonNoirSpeedFactor = 3.2f;          // vitesse du joueur x 3,2
    public const float JetonNoirKnockback = 14f;             // joueur percuté : "projeté au loin"
    // V0.7.25 (EE5) : téléphone piégé décroché par un joueur seul dans la partie (sinon il meurt).
    public const int TrappedPhoneDamage = 20, TrappedPhoneSerenity = 20;
    public const float TrappedPhoneKnockback = 14f;
    // V0.7.25 (11.3) : Tour temporaire d'une Tour rouge (2 minutes) ; (11.4) horloge du Blockhaus qui se fige (50 %).
    public const float TemporaryTourLifetime = 120f, ClockFreezeChance = 0.5f;
    public const float JetonNoirRespawnDelay = 90f;          // entité percutée : réapparaît 1 min 30 plus tard, ailleurs
    // À partir de la Zone 2 : 40 pièces d'échecs décoratives par zone (hors salles uniques) ; V0.7.25 (11.2) : 3 salles uniques (avant :
    // 3 à 5 ; 6 sans structure).
    public const int ChessPiecesPerZone = 40;
    // V0.7.23 (11.2) : dans une zone qui contient une structure (Château ou Blockhaus), seulement 25.
    public const int ChessPiecesWithStructure = 25;
    // Dans l'Échiquier, à partir de la Zone 3 : 5 % des pièces d'échecs décoratives (ni Jetons Noirs, ni salles uniques) ont un volume
    // augmenté de 250 à 500 % (WorldBuilder.GiantChess).
    public const double GiantChessChance = 0.05;
    public const int GiantChessFirstZone = 3;
    public const float GiantChessMinVolume = 2.5f, GiantChessMaxVolume = 5f;
    public const int UniqueRoomsWithStructure = 3, UniqueRoomsWithoutStructure = 6;
    public const float UniqueRoomHeight = 8f;

    // Course : multiplicateur de la vitesse de base selon le nombre d'objets portés (0 à 5).
    static readonly float[] RunMultipliers = { 1.4f, 1.3f, 1.2f, 1.15f, 1.1f, 1.05f };
    public static float RunMultiplier(int itemCount) => RunMultipliers[Mathf.Clamp(itemCount, 0, RunMultipliers.Length - 1)];
    public const float SneakMultiplier = 0.5f;
    // Marche discrète : le personnage se baisse (tête environ 20 % plus bas dans l'animation) ; sa capsule
    // raccourcit d'autant (pieds au même endroit) et la vue à la première personne descend au niveau de sa tête.
    public const float SneakHeightFactor = 0.8f;
    // Note 14 du chapitre 3.2 (V0.6.14) : accroupi sans bouger pendant ce délai, le personnage s'assoit par terre.
    public const float SitOnFloorDelay = 0.8f;
    public const float SneakEyeDrop = 0.3f;
    public const float BaseSpeed = 4f;

    // Premier quota à 500 (exemple du document), +200 à chaque nouvelle manche.
    public static int QuotaForRound(int round) => 500 + (round - 1) * 200;

    // ---------- Évolution du terrain (chapitre 10, V0.6) ----------

    // Génération d'objets de valeur d'une zone, en pourcentage du quota : 100 + 30 x nZone - 10 x nManche (jamais négative ;
    // V0.7.11, avant : 120). Les Super Monticules ne comptent pas dans ce tableau.
    public static int ValuePercent(int round, int zone) => Mathf.Max(0, 100 + 30 * zone - 10 * round);
    // V0.6 : à chaque manche, 2 entités de type "Normal" et 2 de type "Cauchemar" apparaissent par zone (choisies au hasard),
    // et celles de la manche précédente disparaissent. V0.8.1 : toujours 2 entités "Normal" par zone (plus 3 à partir de la
    // manche 4, règle de la V0.7.11).
    public const int NightmaresPerZone = 2;
    public const int NormalsPerZone = 2;

    // Notes 01 et 02 du chapitre 10 : génération d'objets de valeur x2,5 seul (V0.7.11, avant : x3), x2 à deux, x1,5 à trois,
    // x1,2 à quatre.
    public static float ValueBoost(int players) => players <= 1 ? 2.5f : players == 2 ? 2f : players == 3 ? 1.5f : players == 4 ? 1.2f : 1f;

    // V0.4.6 : les objets de valeur sont dans des monticules ; leur nombre tient compte des chances d'obtention.
    // Calcul en nombres entiers : à virgule, l'exe et le navigateur n'arrondissaient pas toujours pareil (un monticule d'écart).
    public static int MoundsForRound(int round, int zone, float boost)
    {
        long value = (long)QuotaForRound(round) * ValuePercent(round, zone) * Mathf.RoundToInt(boost * 10f);
        long perMound = 10L * Items.MoundValueCents(zone);
        return (int)((value + perMound - 1) / perMound);
    }

    // Monticules (note 02 du chapitre 7) : creuser prend 1,2 seconde.
    public const float DigDuration = 1.2f;
    // Avant de creuser, le personnage s'avance de lui-même jusqu'à 0,4 m du monticule (centre à centre, à l'horizontale).
    public const float DigApproach = 0.4f;
    // V0.8.9 (19, Note 10) : avant de creuser un Super Monticule, chaque personnage court jusqu'à lui : il s'arrête à cette distance
    // de son bord, et dispose au plus de ce temps (l'hôte le compte avant la fin du creusage : aucun message de plus).
    public const float SuperDigApproach = 0.35f, SuperDigApproachTime = 1.2f;

    // Manche 1 : les entités de type Normal apparaissent après 2 minutes de jeu, et un seul Cauchemar, dans la Zone 1, après
    // 3 minutes, sans prévenir les joueurs.
    public const int LateSpawnRound = 1;
    public const float LateNightmareDelay = 3f * 60f;
    public const float LateNormalsDelay = 2f * 60f;
    // V0.6.11 : aux manches suivantes, les Cauchemars apparaissent à partir de 90 secondes de jeu (V0.8.1 ; avant : 1 minute ;
    // son Spawn_Manche, une fois par manche, pour les joueurs hors d'un Hub), les Normal à partir de 30 secondes (V0.8.1 ;
    // avant : dès le début de la manche).
    public const float NightmareDelay = 90f;
    public const float NormalsDelay = 30f;

    // ---------- Le Couvre Feu (chapitre 10.1, ex-Abjuration) ----------

    // V0.6 : il apparaît quand le Compteur de Temps affiche 3 minutes (avant : 7), jusqu'à la manche suivante.
    public const float CurfewStart = 3f * 60f;
    // V0.6.8 : plus de brume. Coupure de courant : dans le labyrinthe (hors des Hubs), -1 de sérénité par seconde (avant : 3).
    public const float CurfewLossPerSecond = 1f;
    // V0.7.21 (11.3) : dernier étage d'une Tour ou d'un Donjon plongé dans le noir (5 %) : -1 de sérénité par seconde, caméra qui
    // tremble légèrement.
    public const float DarkTowerLossPerSecond = 1f, DarkTowerShake = 0.12f;
    // Note 02 du chapitre 3.4 (V0.4.10) : à 0 de sérénité, le personnage perd 15 PV par seconde (au lieu de mourir).
    public const int DespairDamagePerSecond = 15;
    // V0.6.8 : dans un Hub, la sérénité remonte de 10 points par seconde.
    public const float CurfewRegenPerSecond = 10f;
    // Non précisé dans le GDD : les néons s'éteignent en 1,2 s (avec le son du générateur) ; lumières et musique reviennent en 3 et 6 s.
    public const float CurfewPowerOff = 1.2f, CurfewPowerOn = 3f, CurfewMusicReturn = 6f;
    // Les néons clignotent pendant les 2 secondes qui précèdent le Couvre Feu (non précisé dans le GDD).
    public const float CurfewWarning = 2f;
    // Note 07 du chapitre 14 (V0.6) : chaque fois qu'un joueur est obnubilé par un son de cloche, il perd 20 de sérénité.
    public const int BellObsessionSerenity = 20;

    // La Reine, La Tour et Le Roi sont 25 % plus grands que la taille de leur modèle (3,33 m) ; le labyrinthe garde au moins
    // 3,6 m sous plafond partout où ils passent (couloirs 4 m, porte de la Zone 2 3,6 m).
    public const float BigEntityScale = 1.25f;

    // Note 01 du chapitre 8 (V0.4.6) : aucune entité (hors piège) n'apparaît à moins de 20 m d'un joueur.
    public const float EntitySpawnClearance = 20f;

    // Note 03 du chapitre 3.4 (V0.4.3) : tué par un Cauchemar, la caméra fixe ses yeux environ 1,5 seconde.
    public const float NightmareStareDuration = 1.5f;
    public const float RoiStareDuration = 1f, TourStareDuration = 1f;   // Le Roi, La Tour : face-à-face plus court (avant : 1,5 s)
    // Roi, Cavalier, Tête de Cloche : la caméra reste encore sur l'exécution après le coup mortel, avant de venir sur le visage.
    public const float ExecutionHold = 0.45f;
    // GDD 12 (V0.4.10) : le son de mort (Perso_Mort) se joue 1 s après la chute à 0 PV.
    public const float DeathSoundDelay = 1f;

    // ---------- La Reine (entité ID 2) ----------

    public const int ReineDamage = 100;
    public const float ReineChaseMultiplier = 1.05f;
    public const float ReineWatchedMultiplier = 2.2f;
    public const float ReineChaseMin = 12f, ReineChaseMax = 15f;    // V0.4.6 (avant : 20 à 30 s)
    public const float ReineSightRange = 20f;
    // V0.4.6 : cri (Dame_Cri) quand elle repère un joueur, audible à 40 m ; ses pas résonnent en écho jusqu'à 30 m.
    public const float ReineScreamRange = 40f;
    public const float ReineStepRange = 30f;
    // V0.4.7 : "en recherche", elle pousse parfois un cri de souffrance (geste de 1,5 s, sans s'arrêter), 12 s d'écart au moins.
    public const float ReineWailMin = 12f, ReineWailMax = 25f, ReineWailDuration = 1.5f;

    // ---------- La Tour (entité ID 3, Cauchemar) ----------

    public const int TourDamage = 100;
    public const float TourWalkMultiplier = 0.343f;      // "modérément lente" ; V0.7.28 : marche blessée, deux fois 30 % plus lente (0,7 -> 0,49 -> 0,343)
    public const float TourRunMultiplier = 1.4f;          // V0.4.6 : elle court (vers sa distance d'attaque, ou la localisation tampon)
    public const float TourAttackDistance = 20f;          // V0.4.6 : au-delà, elle court vers le joueur avant de canaliser
    public const float TourRunLimit = 20f;                // temps de course cumulé sur un même joueur, puis elle abandonne
    public const float TourIgnore = 6f;                   // puis ne le prend plus pour cible pendant 6 s
    public const float TourSightRange = 50f;
    public const float TourStepRange = 30f;
    public const float TourSurveyMin = 7f, TourSurveyMax = 15f, TourSurveyDuration = 2f;
    public const float TourTurnBackChance = 0.3f;
    public const float TourChannel = 3f;
    public const float TourChargeSpeed = 45f;            // "à la vitesse de la lumière" : quasi instantané
    public const float TourKnockback = 10f;

    // ---------- Le Fou (entité ID 7, Cauchemar, V0.4.5) ----------

    public const int FouDamage = 20;
    public const float FouRunMultiplier = 1.5f;
    public const float FouRunMin = 2f, FouRunMax = 5f;      // durée d'une course
    public const float FouWalkMin = 4f, FouWalkMax = 10f;   // marche avant la course suivante
    public const float FouTurnBackChance = 0.3f;
    public const float FouBellsRange = 30f;
    // V0.4.6 : la caméra "le voit" s'il est à l'écran, sans mur entre eux, et à moins de 20 m du joueur.
    public const float FouSightRange = 20f;
    public const float FouStareTime = 1.5f;                 // regardé 1,5 s : il attaque (regard détourné avant : il danse)
    public const float FouSwapCooldown = 5f;                // après un échange, 5 s sans pouvoir lancer son attaque
    public const float FouChaseDuration = 5f;               // en chasse, il court vers le joueur, puis danse
    public const float FouKillDistance = 0.8f;
    public const float FouDanceDuration = 3f;
    public const float FouBellsTail = 1.4f;                 // les grelots ne se coupent pas net : écho planant
    public const float FouHuntRange = 25f;                  // V0.6.10 : "en recherche", il se dirige vers un joueur à 25 m ou moins (avant : 30)

    // ---------- Le Roi (entité ID 8, Cauchemar, V0.4.4) ----------

    public const float RoiWalkMultiplier = 0.7f;            // "légèrement lente"
    public const float RoiWalkMin = 7f, RoiWalkMax = 15f;   // marche avant un arrêt
    public const float RoiPauseMin = 2f, RoiPauseMax = 5f;  // arrêt, totalement immobile
    public const float RoiTurnBackChance = 0.2f;            // V0.4.7 (avant : 10 %)
    public const float RoiBeaconCooldown = 40f;             // après avoir atteint une Balise
    // V0.4.7 : plus de brume ni d'aura blanche autour de lui ; les lumières à moins de 30 m clignotent frénétiquement.
    public const float RoiLightRange = 30f;
    public const float RoiAmbienceRange = 30f;              // V0.4.9 : musique d'ambiance (Roi_Autour) autour de lui
    public const float RoiSightRange = 20f;
    public const float RoiSenseRadius = 6f;                 // tout près, il sent le joueur même dans son dos
    public const float RoiAimFirst = 1.5f, RoiAimAgain = 1f; // V0.4.7 : il lève le bras 1,5 s ; V0.4.9 : chaîne relancée 1 s après la rupture (avant : 1 + 1,5 s)
    // "À grande vitesse" ; V0.4.6 : lancée seulement si le joueur est en ligne de vue, elle le suit jusqu'à lui.
    public const float RoiChainSpeed = 26f;                 // 20 m/s x 1,3
    public const float RoiChainRadius = 0.7f;               // la pointe touche le joueur à moins de 70 cm
    public const int RoiBreakPresses = 3;                   // appuis sur Espace pour rompre la chaîne (V0.4.6, avant : 5)
    public const int RoiBreakPressesAgain = 2;              // V0.6.12 : chaînes relancées après s'être libéré, même agression
    // V0.4.7 : "vitesse normale x 2", soit le doublement déjà appliqué (avant : 2) : quatre fois sa vitesse de marche.
    public const float RoiPullMultiplier = 4f;
    public const float RoiChaseMultiplier = 0.5f;           // en chasse, il avance lentement vers sa proie
    public const float RoiKillDistance = 0.8f;

    // ---------- Le Cavalier (entité ID 9, Cauchemar, V0.4.7) ----------

    public const int CavalierDamage = 100;
    public const float CavalierWalkMultiplier = 1.2f;       // "modérément rapide" : moins vite que la course (x1,4)
    public const float CavalierRunMultiplier = 3.2f;        // quand le joueur traqué ne le regarde pas (V0.7.4, avant : 3,5)
    public const float CavalierSightRange = 20f;
    public const float CavalierSenseRadius = 6f;            // même dans son dos
    public const float CavalierGallopRange = 30f;
    public const float CavalierHitDistance = 0.8f;
    public const float CavalierChaseDistance = 45f;         // compteur de distance : au-delà, il abandonne (V0.6.7, avant : 50)
    public const float CavalierFaceDistance = 3f;           // plus près, le personnage doit en plus lui faire face (V0.4.10, avant : 7)
    public const float CavalierFaceAngle = 60f;             // écart maximal entre l'orientation du personnage et le Cavalier
    public const float CavalierIgnore = 5f;                 // compteur de distance atteint : ne traque plus ce joueur pendant 5 s (V0.7.33, avant : 2)
    public const float CavalierHubIgnore = 2f;              // joueur traqué entré dans le Hub (ou perdu) : 2 s
    public const float CavalierStompMin = 6f, CavalierStompMax = 14f, CavalierStompDuration = 1.5f;
    public const float CavalierTurnBackChance = 0.2f;
    // GDD 12 (V0.6.11) : Cavalier_Immobilise seulement s'il a parcouru plus de 4 m depuis sa dernière immobilisation.
    public const float CavalierTerrorDistance = 4f;

    // ---------- Le Réveil (entité ID 10, Monticule de terre, V0.4.7) ----------

    public const int ReveilDamage = 50;
    public const float ReveilSpeedMultiplier = 1.2f;        // V0.6 (avant : 1,05)
    public const float ReveilWake = 0.8f;                   // bond sur place et mise en marche du mécanisme
    public const float ReveilChase = 5f;
    public const float ReveilBlastRadius = 2f;
    public const float ReveilKnockback = 9f;

    // ---------- Le Pion (entité ID 4, Normal) ----------

    public const int PionDamage = 30;
    public const float PionHabitat = 30f;
    public const float PionWatchDistance = 5f;
    public const float PionCuriousMin = 12f, PionCuriousMax = 15f;
    public const float PionRushMultiplier = 1.4f;
    // V0.7 : un double aboiement à 7 m ou moins d'un Pion curieux a 20 % de chance de le faire fuir ; il ne peut plus être
    // curieux pendant 1 minute.
    public const float PionScareRange = 7f, PionScareChance = 0.4f, PionScareCooldown = 60f;        // il "se met à courir" : vitesse de course d'un joueur
    public const float PionKnockback = 6f;

    // ---------- Pions Améliorés (V0.7.29, 8.4, 8.12, 8.13) ----------

    // À partir de la zone 3, chaque Pion d'un groupe peut naître dans une variante améliorée (un seul par groupe au plus).
    public const int PionVariantMinZone = 3;
    // V0.7.30 : 10 % de chance pour chacune des quatre variantes.
    public const float PionDominateurChance = 0.10f, PionNerveuxChance = 0.10f, PionHypnotiseurChance = 0.10f, PionRoiCanardsChance = 0.10f;
    // Pion Dominateur (ID 12) : 0 de dégâts ; il court 7 s en traînant le joueur soumis (laisse de 5 m : Collier à Laisse).
    // V0.7.30 : 6 s en état curieux ; il court 2 fois plus vite que d'habitude en traînant le joueur, moins 30 % (x 1,4).
    public const int DominateurDamage = 0;
    public const float DominateurLeadTime = 7f, DominateurCuriousDelay = 6f, DominateurLeadSpeed = 2f * 0.7f;
    // Pion Nerveux (ID 13) : fusil à pompe sorti 3 à 5 s (V0.7.30 ; avant : 4 à 8 s), tir à moins de 7 m, 100 de dégâts ; 6 s
    // en état curieux (V0.7.30). Recul et délai avant de ranger l'arme après le tir : non précisés dans le GDD.
    public const int NerveuxDamage = 100;
    public const float NerveuxAimMin = 3f, NerveuxAimMax = 5f, NerveuxRange = 7f, NerveuxCuriousDelay = 6f;
    // V0.7.30 (8.14) Pion Hypnotiseur (ID 14) : 30 de dégâts, 6 s en état curieux ; pendule visible à 15 m ; regardée 7 s de suite,
    // il attaque. Non précisés dans le GDD : 2 s sans regard avant de la ranger, 0,9 s par balancement, zoom jusqu'à 55 % du champ
    // de vision au bout de 7 s ; en recherche, il se place à 4 m devant le joueur (dans un cône de 35°) et abandonne après 20 s.
    public const int HypnoDamage = 30;
    public const float HypnoCuriousDelay = 6f, HypnoRange = 15f, HypnoAttackLook = 7f, HypnoUnwatchedDelay = 2f;
    public const float HypnoSwingTime = 0.9f, HypnoZoomFov = 0.55f, HypnoShowDistance = 4f, HypnoShowAngle = 35f, HypnoSeekTimeout = 20f;
    // V0.7.30 (8.15) Pion Roi des Canards (ID 15) : 60 de dégâts, 10 s en état curieux ; son canard volé, 8 Pions apparaissent à
    // 20 m du voleur et le chassent 12 s.
    public const int RoiCanardsDamage = 60, RallyPions = 8, RoiCanardsJumps = 3;
    public const float RoiCanardsCuriousDelay = 10f, RallyDistance = 20f, RallyChaseTime = 12f, RollingDuckRange = 4f;
    public const float NerveuxKnockback = 7f, NerveuxHolsterDelay = 0.8f;
    // V0.9.2 : 0,4 s avant le tir, le joueur visé est immobilisé et sa caméra, qu'il ne contrôle plus, se tourne vite vers le Pion.
    public const float NerveuxLockTime = 0.4f;
    // V0.9.2 : quand il sort son arme, la caméra de chaque joueur à moins de 8 m se tourne vite vers lui, sans contrôle possible,
    // puis est rendue dès qu'elle pointe vers lui (0,35 s au moins, le temps que l'inclinaison suive ; 1 s au plus).
    public const float NerveuxGlanceRange = 8f, NerveuxGlanceMin = 0.35f, NerveuxGlanceMax = 1f;
    // Léger zoom pendant ce regard forcé (part du champ de vision), atteint en 0,25 s et quitté en 0,6 s.
    public const float NerveuxGlanceFov = 0.8f, NerveuxGlanceZoomIn = 0.25f, NerveuxGlanceZoomOut = 0.6f;
    // V0.9.2 : en état curieux, il se déplace dès qu'un mur lui cache le joueur, jusqu'à l'avoir en vue pendant 0,25 s de suite.
    public const float NerveuxSightHold = 0.25f;

    // ---------- La Cloche (entité ID 5, Normal) ----------

    // V0.6 : plus de dégâts toutes les 2 secondes ; arrivée à 0,4 m de sa proie, elle explose et tue les joueurs à moins de 2 m.
    public const int ClocheDamage = 80;                   // V0.6.10 (avant : 100) : l'explosion blesse, elle ne tue plus forcément
    public const float ClocheSightRange = 18f;           // V0.6.11 (avant : 25 m ; V0.4.9 : 50 m)
    public const float ClocheStopDistance = 0.4f;
    public const float ClocheBlastRadius = 2f;
    public const float ClocheKnockback = 8f;
    public const float ClocheSearchMin = 50f, ClocheSearchMax = 70f;
    public const float ClocheSearchMultiplier = 1.5f;

    // ---------- Cloches Améliorées (V0.7.32, 8.5 et 8.16 à 8.19) ----------

    public const int ClocheVariantMinZone = 3;
    public const float ClocheVariantChance = 0.10f;       // pour chacune des quatre variantes
    // Cloche Ailée (ID 16) et Cloche à Ressort (ID 17) : 70 de dégâts ; plus personne d'obnubilé : 5 s sans obnubiler.
    public const int ClocheAmelioreeDamage = 70;
    public const float ClocheRecoverTime = 5f;
    public const float AileeMaxHeight = 10f;              // au-dessus du niveau du Hub
    public const float RessortHopMin = 2f, RessortHopMax = 4f, RessortHighCeiling = 10f, RessortHighMin = 4f, RessortHighMax = 8f;
    // Cloche d'Alerte (ID 18) : approche (vitesse x1,5, non précisée) jusqu'à 12 m, perd sa proie à 25 m, alerte de 10 s (un
    // aller-retour par seconde), Cauchemars attirés à 60 m. Portée du regard forcé pendant l'alerte : 60 m (non précisée).
    public const float AlerteApproach = 1.5f, AlerteActivate = 12f, AlerteLose = 25f, AlerteDuration = 10f, AlerteSwing = 1f, AlerteLure = 60f;
    // Cloche de Combat (ID 19) : 40 de dégâts, vue à 15 m, 5 s de chasse (10 dans le GDD), tintement toutes les 3 s, coup à 1 m. Vitesse de course,
    // force de la projection et durée du coup : non précisées.
    public const int CombatDamage = 40;
    public const float CombatSight = 15f, CombatChase = 5f, CombatRing = 3f, CombatReach = 1f, CombatRun = 1.6f, CombatKnockback = 36f;
    public const float CombatHitTime = 0.45f, CombatPunchTime = 1f, CombatHurlTime = 1.5f, CombatHurlReach = 0.8f;

    // Une action bruyante (aboiement, saut, objet ramassé ou posé) trahit un joueur accroupi pendant ce délai.
    public const float NoiseMemory = 0.6f;

    // ---------- Baba Yaga (entité ID 20, Sanction, V0.8.3, 8.20) ----------

    public const int BabaDamage = 100;
    public const float BabaSpawnDistance = 25f;           // elle apparaît à 25 m du joueur isolé
    public const float BabaCuriousDistance = 15f;         // elle court jusqu'à 15 m, puis passe en état curieux
    // V0.8.4 : cachée par un mur, elle se déplace pour le revoir, même plus près ; elle ne s'arrête qu'à 3 m (non précisé).
    public const float BabaCuriousMin = 3f;
    public const float BabaCuriousSlack = 6f;             // s'il s'éloigne au-delà de 21 m, elle se remet à courir (non précisé)
    // V0.8.4 (Note 02) : plus de bond au bout de 20 s d'état curieux. À moins de 0,8 m l'un de l'autre (qu'elle s'approche ou que le
    // joueur s'approche d'elle), elle l'immobilise et le tue.
    public const float BabaKillDistance = 1.2f;           // V0.8.5 (8.20 ; avant : 0,8)
    public const float BabaKillTime = 0.6f;               // du moment où elle l'immobilise au coup mortel (non précisé)
    public const float BabaLeaveTime = 7f;                // elle s'enfuit et disparaît au bout de 7 s
    // V0.8.4 : elle s'enfuit si sa proie s'approche à moins de 18 m d'un autre joueur (30 m auparavant ; l'isolement de la Lumière
    // Rouge reste à 30 m, RedIsolationRange).
    public const float BabaFleeRange = 18f;
    // V0.8.4 : en état curieux, une Balise à moins de 5 m du joueur (7 m auparavant) est volée (mise dans sa poche).
    public const float BabaBeaconRange = 5f;
    public const float BabaGrabReach = 0.8f;              // distance de la Balise à laquelle elle la saisit (non précisé ; 1,3 m auparavant)
    public const float BabaGrabTime = 0.7f;               // durée du grand geste du bras (non précisé ; 1,2 s auparavant)
    public const float BabaStealTimeout = 10f;            // Balise hors d'atteinte : elle y renonce (non précisé)
    // V0.8.4 : elle traîne le cadavre de sa victime puis disparaît avec lui (durée non précisée : celle de sa fuite).
    public const float BabaStareDuration = 1.05f;         // la caméra de la victime reste sur son masque
    public const float BabaDragTime = 7f;
    public const float BabaRunMultiplier = 1.5f;          // vitesse de course (non précisée)

    // ---------- Lumière Rouge (10.3, V0.8.3) ----------

    // Bouton Rouge du Hub qui la déclenche : Lumière Rouge en zone 5 pour la manche en cours, puis dans 1 zone au hasard à chaque manche
    // (V0.8.5 ; avant : 2), jamais la même deux manches de suite.
    public const int RedLightHub = 5, RedLightZonesPerRound = 1;
    // Isolé : aucun autre joueur à moins de 30 m pendant plus de 10 s d'affilée ; V0.8.5 : 60 s s'il n'y a qu'un joueur dans la partie.
    public const float RedIsolationRange = 30f, RedIsolationTime = 10f, RedIsolationTimeSolo = 60f;
    public static readonly Color RedLightColor = new Color(1f, 0.12f, 0.08f);

    // ---------- La Tête de Cloche (entité ID 11, Sanction, V0.6) ----------

    public const int TeteDamage = 100;
    public const float TeteSpawnDistance = 30f;            // elle apparaît à 30 m du joueur sanctionné
    public const float TeteSteadyTime = 7f, TeteFullSpeedTime = 20f, TeteMaxMultiplier = 2.5f;          // V0.7.4 (avant : 2)
    public const float TeteKillDistance = 1.4f;             // V0.8.6 (avant : 1,2 ; V0.7.4 : 0,8)
    public const float TeteLeaveDistance = 20f;            // elle disparaît à 20 m du cadavre
    public const float TeteLeaveMultiplier = 0.4f;         // "en se déplaçant lentement"
    public const float TeteRingSlow = 3f, TeteRingFast = 0.5f, TeteRingNear = 5f;
    public const float TeteSightRange = 30f;               // obnubile les joueurs en vision directe
    public const float TeteKillHold = 0.63f;               // immobilisé, puis le coup mortel
    public const float TeteKillAnimSpeed = 1f / 0.7f;      // animation d'attaque accélérée pour tenir dans ce délai
    public const float TeteStareDuration = 1.05f;          // la caméra de la victime plonge dans ses yeux

    // Vitesse de la Tête de Cloche (multiple de la marche d'un joueur) après 't' secondes de traque : celle du joueur les
    // 7 premières secondes, puis elle accélère chaque seconde jusqu'à 2x au bout de 20 secondes.
    public static float TeteSpeed(float t) =>
        t < TeteSteadyTime ? 1f : Mathf.Lerp(1f, TeteMaxMultiplier, Mathf.Clamp01(Mathf.Floor(t - TeteSteadyTime + 1f) / (TeteFullSpeedTime - TeteSteadyTime)));

    // Délai entre deux coups de marteau sur sa tête : 3 s de loin, jusqu'à 0,5 s à moins de 5 m du joueur traqué.
    public static float TeteRingDelay(float distance) =>
        Mathf.Lerp(TeteRingFast, TeteRingSlow, Mathf.InverseLerp(TeteRingNear, TeteSpawnDistance, distance));

    // V0.8.6 (performances) : chaque amélioration peut être coupée ici (false : comportement d'avant).
    // 1. Petit décor immobile fusionné par blocs de 10 m (WorldBuilder.MergeStaticDecor ; jamais les monticules).
    // 2. Zone masquée : ses animations purement visuelles (bougies, lustres, ampoules qui se balancent...) sont en pause.
    // 3. Zone masquée : toutes ses lumières sont éteintes (néons, bougies et autres lampes), même près de la caméra.
    // 4. Reflets : chaque capture est étalée sur plusieurs images (une face par image), une seule à la fois ; pas de capture dans
    //    une zone masquée.
    public static bool PerfMergeDecor = true, PerfPauseHiddenZones = true, PerfHiddenZoneLights = true, PerfProbeSlicing = true;
    // V0.8.8 (performances : ravins, cours du Château et Blockhaus, où la vue passait de 45 à 80 m, puis 60 m, désormais 50 m) :
    // 5. Petit décor (5 m au plus, décor fusionné compris) à plus de FarDecorRange de la caméra : plus dessiné (le brouillard le
    //    cachait déjà presque entièrement). Sa collision reste. WorldStreamer.
    // 6. Lampe allumée seulement si elle peut éclairer ce que voit la caméra : distance de vue + portée de la lampe (au lieu de 90 m
    //    pour toutes). WorldStreamer.CullLamps.
    // 7. Lampe qui n'éclaire rien à moins de FarDecorRange de la caméra : calculée par sommet (FlickerLight.SetDistant).
    public static bool PerfFarDecorCull = true, PerfLampByView = true, PerfDistantLampsVertex = true;
    public const float FarDecorRange = 50f;
    // V0.8.10 (performances) : 8. Part des lampes du décor encore allumées après WorldBuilder.ThinLights qui perdent leur lumière
    // (l'ampoule reste allumée), les mieux relayées par une voisine d'abord (WorldBuilder.ThinLightShare). 0 : comme avant.
    public static float PerfThinLightShare = 0.15f;

    // Traits de craie grise animés dans les angles de l'Échiquier (WorldBuilder.Chalk). false : comme avant.
    public static bool ChalkLines = true;

    // ---------- Terrain (chapitre 9, V0.6.5) ----------

    // Hauteur maximale d'une salle : nZone x 10, sans excéder 35 mètres (V0.8.1 ; V0.8 : 40 m ; avant : 50 m).
    public static float MaxRoomHeight(int zone) => Mathf.Min(10f * zone, 35f);
    // V0.8.5 (11.1) : nombre de salles de plus de 25 m de haut dans une zone : 3 à 6 en zone 3, 6 à 12 en zone 4, 8 à 16 en zone 5
    // (autres zones : non précisé, rien d'imposé ; min = max = -1).
    public const float TallRoomHeight = 25f;
    public static (int min, int max) TallRoomCount(int zone) =>
        zone == 3 ? (3, 6) : zone == 4 ? (6, 12) : zone == 5 ? (8, 16) : (-1, -1);
    // V0.8.6 (11.2) : salles Haute Unique : 40 % des salles d'Échiquier (hors structure) de plus de 25 m, carrées, de 26 m au moins ;
    // 1er étage à 8 m, 2e à 16 m. Zones 6 et suivantes (nombre de salles hautes non précisé) : bornes de la zone 5.
    public const float HighRoomShare = 0.4f, HighRoomMinHeight = 26f, HighRoomFirst = 8f, HighRoomSecond = 16f;
    public static (int min, int max) HighRoomTallCount(int zone) => zone >= 6 ? TallRoomCount(5) : TallRoomCount(zone);
    // Chapitre 11.2 (V0.7.11) : au moins 4 tunnels par zone d'Échiquier (hors Zone 1).
    public static int MinTunnels(int zone) => zone < 2 ? 0 : 4;
    // Salles de plus de 21 m : la moitié seulement ont les grandes plateformes (au moins 10 m²).
    public const float LargePlatformChance = 0.5f;
    // Chapitre 9.2 (V0.6.6) : les zones sont générées à la création de la partie, derrière un écran de chargement.
    // V0.8.3 : 5 zones seulement (V0.7.30 : 6 ; avant : 8) ; aucune autre n'est générée. Au bout de la Zone 5, le Hub VI
    // (ouvert par les glyphes) est un cul-de-sac : ni Balise principale, ni Bouton Rouge, ni porte au nord.
    public const int InitialZones = 5;
    public const int DeadEndHub = InitialZones + 1;
    // V0.7.30 (Note 03) : une zone sans joueur met ses entités en pause au bout de ce délai.
    public const float ZonePauseDelay = 10f;
    // Chapitre 11.2 (V0.7.11) : au moins 4 ponts suspendus par zone d'Échiquier (hors Zone 1), au moins 2 toboggans (V0.7.27) à partir
    // de la Zone 3.
    public static int BridgesInZone(int zone) => zone < 2 ? 0 : 4;
    public const int BridgeBreakPlayers = 3;
    public const float BridgeFallCleanup = 2f;
    public const float ArchChance = 0.25f;
    // Chapitre 11 (V0.7.14) : structures (Château ou Blockhaus) posées dans les zones d'Échiquier : toujours une en Zone 2, puis
    // 70 % de chance (V0.7.17 ; avant : 60 %) par zone à partir de la Zone 3 ; Château une fois sur deux. 3 entrées par rempart, 3 ponts par ravin, espacés
    // d'au moins 30 m. V0.7.30 : une zone sans structure est toujours suivie d'une zone avec structure (Terrains).
    public const float StructureChance = 0.7f, ChateauChance = 0.5f;
    public const int BothStructuresZones = 5;   // V0.8.3 : au moins 1 Château et 1 Blockhaus dans les 5 premières zones (avant : 6, puis 8)
    public const int StructureCrossings = 3;
    public const float CrossingSpacing = 30f;
    // Ravins prolongés à l'est et à l'ouest de la zone, jusque dans le brouillard (WorldBuilder.EndlessRavines) ; false : comme avant,
    // arrêtés par le mur du bord. Longueur en cellules de 5 m (65 m : plus loin que la vue, 50 m).
    public static bool EndlessRavines = true;
    public const int EndlessRavineCells = 13;
    // Chapitre 10.3 (V0.6.8) : renfoncements en biseau des couloirs, rambardes des très hautes salles, fenêtres brutalistes, statue.
    public const float BevelChance = 0.15f;
    public const float RailRoomHeight = 20f, RailStairMaxWidth = 6f, RailPlatformLevel = 10f, RailChance = 0.25f;
    public const float WindowRoomHeight = 30f, WindowMinLevel = 20f, LitWindowChance = 0.1f;

    // ---------- Scénarisation (chapitre 15, V0.6.14) ----------
    // V0.7.32 (17.7) : zone du chien (Perso 9) et de la Carte Magnétique 2 ; caméra brouillée 2 secondes ; texte six fois plus grand que
    // "L.I.V." sur sa porte (trois fois dans le GDD, doublé ensuite).
    public const int SecretDogZone = 4;
    // Chien à 5 m au plus de la caméra qu'il fixe. V0.7.33 (19, Note 02) : à 1 m (à l'horizontale) de l'objectif.
    public const float SecretDogMaxDistance = 5f;
    public const float SecretDogDistance = 1f;
    public const float SecretDogBlur = 2f, SecretDogTextScale = 6f;
    // 15.3 (V0.7) : le cadavre de Tête de Cloche (Carte Magnétique 1) ; une seconde après qu'on a pris la carte, sa tête, ses
    // bras et ses jambes s'agitent et il crache des étincelles pendant 1 seconde. Un joueur proche (CorpseScareRange) qui le
    // regarde a des pulsations cardiaques et perd 20 points de sérénité. V0.8.8 (17.3, 19 Note 03) : toujours dans une salle
    // fermée du Blockhaus le plus proche des joueurs (Terrains.SecretCorpseZone ; avant : la zone 3).
    // V0.8 (17.3) : Salle du Tableau, dans l'Échiquier de la zone 5, haute de 26 m (V0.8.3 ; V0.8.1 : 30 m ; avant : 40 m) ; derrière le tableau,
    // un tunnel caché de 10 m mène au Hub 0.
    public const int PaintingRoomZone = 5;
    public const float PaintingRoomHeight = 26f, PaintingTunnelLength = 10f;
    // V0.8.2 (17.3) : chute dans la boîte vide de Rasput du Hub 0, jusqu'au Bureau SYM : fondu au noir au fond du puits de la boîte de Rasput, avant de reparaître au-dessus du trou du plafond du Bureau SYM.
    public const float SymFallFade = 0.2f;
    // V0.8.5 (17.3) : 1 s de chute dans le noir sous la boîte de Rasput, avant d'arriver au Bureau SYM.
    public const float SymFallTime = 1f;
    public const float CorpseTwitchDelay = 1f, CorpseTwitchDuration = 1f, CorpseScareRange = 15f;
    public const int CorpseScareSerenity = 20;
    // Tunnel derrière l'Écran des Logs du Hub 1 : porte métallique à 10 m de l'entrée, puis la Control Room (V0.7 : 16 x 24 m,
    // 16 m entre la sortie du tunnel et le mur opposé). V0.7.8 : 12 x 18 m (12 m entre la sortie du tunnel et le mur opposé).
    // V0.7.5 : caméras de sécurité de l'écran de la Control Room, des yeux d'une même zone séparés d'au moins 20 m.
    public const float ControlCameraSpacing = 20f;
    public const float TunnelDoorDistance = 10f, ControlRoomWidth = 18f, ControlRoomLength = 12f, ControlRoomHeight = 6f;
    // La musique s'efface sur ces premiers mètres du tunnel (et revient en rentrant dans le Hub).
    public const float TunnelMusicFade = 6f;
    public const float StatueFilledRoomChance = 0.5f, StatueDogHeadChance = 0.05f;
    // Tête de chien de la statue : base du cou (fractions de l'emprise de la statue) et taille (fraction de sa hauteur).
    public const float StatueNeckHeight = 0.85f, StatueHeadBase = 0.805f, StatueNeckX = 0.5f, StatueNeckZ = 0.6f, StatueDogHeadSize = 0.18f;
    public static int SlidesInZone(int zone) => zone < 3 ? 0 : 2;   // V0.7.27 : au moins 2 toboggans (avant : 3)

    // ---------- Glyphes (chapitre 9, V0.6) ----------

    public const int GlyphTypes = 3;
    // 18 (Tutoriel) : numéro de zone fictif de ses glyphes.
    public const int TutorialGlyphZone = 90;
    // V0.7.9 (9.3) : 3 glyphes différents par zone (un de chaque type), à au moins 40 m les uns des autres.
    public const float GlyphSpacing = 40f;
    public static int NeutralGlyphId(int zone, int type) => zone * 100 + 50 + type;
    // V0.7.9 : glyphes sous boîtier de verre : 1 en Zone 1, 2 en Zone 2, tous à partir de la Zone 3.
    public static int BoxedGlyphs(int zone) => Mathf.Clamp(zone, 1, GlyphTypes);
    // Icônes de pattes au-dessus d'un glyphe, selon le nombre de joueurs en jeu (chapitre 18.1, V0.7.33 : 1 ; 2-4 ; 5-6, avant :
    // 1 ; 2-3 ; 4-5 ; 6).
    public static int GlyphPaws(int players) => players <= 1 ? 1 : players <= 4 ? 2 : 3;
    // Durée de l'ordre de chaque glyphe (immobile et accroupi, aller à la niche, aboyer).
    public static readonly float[] GlyphDuration = { 7f, 30f, 7f };   // V0.8.1 (V0.7.11 : 8, 30, 8 ; avant : 10, 30, 10)
    public const float GlyphSitDelay = 3.5f;     // "Assis !" : assis au bout de 3,5 secondes (V0.7.4)
    public const float GlyphSitHold = 6f;        // V0.8.3 (10.2) : ... et pas relevé avant 6 secondes (avant : jusqu'à la fin)
    public const float GlyphBarkGap = 3.5f;      // "Aboie !" : au plus 3,5 secondes consécutives sans aboyer (V0.7.4, avant : 3)

    // ---------- Super Monticules (chapitre 10.2, V0.7.2) ----------

    // 6 + nZone x 2 par zone (V0.7.11, avant : 4 + nZone x 2), 16 au plus, dès la Zone 1 ; 40 % plus gros qu'un monticule ;
    // aucun vide, escalier, obstacle, monticule, œil ou mur à moins de 0,4 m de leur bord.
    public const int MaxSuperMoundsPerZone = 16;
    public static int SuperMoundsInZone(int zone) => Mathf.Min(MaxSuperMoundsPerZone, 6 + zone * 2);
    public const float SuperMoundScale = 1.4f, SuperMoundClearance = 0.4f;
    // Traces de pattes (chapitre 18.1, Calcul des Icônes, V0.7.33 : leur propre barème, 1 ; 2-5 ; 6, avant : celui des glyphes).
    public static int SuperMoundPaws(int players) => players <= 1 ? 1 : players <= 5 ? 2 : 3;
    // Objet déterré (chances d'apparition).
    // V0.7.11 : peluches 20 / 15 / 10 / 5 %, puis 6,25 % pour chacun des huit objets (le "Ballon" du tableau est la Super Balle).
    public static readonly (ItemType type, float chance)[] SuperMoundLoot =
    {
        (ItemType.PelucheLapin, 0.2f), (ItemType.PeluchePingouin, 0.15f), (ItemType.PelucheSinge, 0.1f), (ItemType.PelucheChat, 0.05f),
        (ItemType.Trampoline, 0.0625f), (ItemType.BouleDisco, 0.0625f), (ItemType.Television, 0.0625f), (ItemType.Megaphone, 0.0625f),
        (ItemType.Metronome, 0.0625f), (ItemType.SuperBalle, 0.0625f), (ItemType.Collier, 0.0625f), (ItemType.Lunettes, 0.0625f),
    };
    public const float DiscoMusicRange = 10f;     // musique disco d'une Boule de Disco posée

    // ---------- Faim (chapitre 3.5, V0.7.2) ----------

    public const int MaxHunger = 100;
    // Dès le Bouton Rouge : -1 toutes les 8 secondes. À 0, -15 PV par seconde (non lissé), comme à 0 de sérénité.
    public const float HungerTick = 8f;
    public const int StarveDamagePerSecond = 15;
    // La gamelle d'un Hub (interactive à 99 de faim ou moins) : +20 de faim contre 20 croquettes (moins si on a moins faim).
    public const int MealHunger = 20;
    public const float EatDuration = 0.8f;

    // ---------- Balises (chapitre 7.1) ----------

    // V0.7.2 : plus de Chargeur ; les Balises des Hubs restent chargées en permanence.

    // ---------- Téléporteur (7.2) ----------

    public const float DeviceRange = 1f;
    public const float TeleportChannel = 3f;
    // Téléporteur Inversé (7.9, V0.6.10) : 5 fois plus grand qu'un Téléporteur ; 120 secondes de recharge après un voyage.
    public const float ReverseTeleporterScale = 5f, ReverseTeleporterCooldown = 120f;
    public const float TeleportSpeed = 70f;   // boule d'énergie le long des liens
    // V0.8.8 (3.3, 19 Note 11) : Bouton Skip : 10 croquettes par tranche complète de 10 s restant au Compteur de Temps, 300 au plus.
    public const int SkipBonusPerSlice = 10, SkipBonusMax = 300;
    public const float SkipBonusSlice = 10f;
    public const float TeleportSkipDelay = 5f; // V0.7.4 : "[sauter] Passer" après 5 secondes de voyage

    // ---------- Télévision, Trampoline, Cloche Décorative (7.6 à 7.8 ; V0.7.2 : trouvés dans les Super Monticules) ----------

    public const float TvHeight = 0.8f * 1.8f, TrampolineHeight = 0.3f * 1.8f, BellHeight = 0.8f * 1.8f;
    public const float TvSoundRange = 10f;
    // V0.7.24 (17.4, S3) : une Télévision qui lit la Cassette diffuse l'enregistrement à 10 m, puis reprend son cours 50 s plus tard.
    public const float CassetteRange = 10f, CassetteDuration = 50f;
    // Trampoline : un peu moins que la hauteur entre le sol du Hub et le haut du Chapiteau.
    public const float TrampolineJumpFraction = 0.9f;
    // V0.7.11 (7.6) : Cloches Décoratives en hauteur dans les zones 2+ : 3 en Zone 2, 4 en Zone 3, 5 dans les zones 4 et +.
    public static int HangingBellsInZone(int zone) => zone < 2 ? 0 : zone == 2 ? 3 : zone == 3 ? 4 : 5;
    // Cloche Décorative : son tintement s'entend (et obnubile) en ligne de vue, jusqu'à cette distance.
    public const float BellSightRange = 80f;

    // ---------- Rasput (chapitre 4) ----------

    public const float RasputIdleClose = 10f;    // sans achat pendant 10 s, il rentre dans sa boîte
    public const float RasputSmile = 3f;         // il sourit 3 s après un achat
    public const float RasputStareDuration = 2f; // la caméra de sa victime reste sur son visage
    public const float RasputCooldown = 5f;      // après avoir frappé, impossible de l'appeler pendant 5 s
}

public enum ItemType
{
    None = 0, CuisseDePoulet = 1, Canard = 2, PostIt = 3, Cle = 4, Balise = 6, Chargeur = 7, Teleporteur = 8,
    // V0.7.10 : plus de Balise Améliorée (9 ne sert plus). V0.7.11 : plus de Boussole (5) ni de Station Curative (10).
    Os = 11, Canon = 12, Television = 13, Trampoline = 14, ClocheDecorative = 15,
    // V0.7.2 : plus d'Arcades (ni Jeton WOOF, ni tickets, ni anciennes boules : 16 à 20, 26 et 27 ne servent plus). Peluches et
    // Boule de Disco (arc-en-ciel) sortent des Super Monticules. (Chargeur, 7 : supprimé.)
    PelucheLapin = 21, PeluchePingouin = 22, PelucheSinge = 23, PelucheChat = 24,
    BouleDisco = 25,
    // V0.6.10 (7.9) : Téléporteur Inversé, posé d'office au centre du Hub où il est acheté (pas dans l'inventaire).
    TeleporteurInverse = 28,
    // V0.6.13 (7.10, O12 depuis la V0.7.2) : Protocole, posé au sol du Hub de départ.
    Protocole = 29,
    // V0.6.14 (15.4, S1) : Carte Magnétique 1, dans la main du cadavre de Tête de Cloche (Zone 3) ; ouvre la porte du tunnel.
    CarteMagnetique1 = 30,
    // V0.7.4 (15.4, S2) : Carte Magnétique 2 ; ouvre la porte entre la Control Room et le Vestiaire (pour l'instant : /give S2).
    CarteMagnetique2 = 31,
    // V0.7.24 (17.4, S3) : Cassette VHS, dans un casier de la Control Room ; jouée par une Télévision (TvScreen.PlayCassette).
    Cassette = 46,
    // V0.7.27 (17.4, S4) : Liste des Sujets, dans un casier du Vestiaire ; se lit en main comme le Protocole.
    ListeSujets = 47,
    // V0.7.31 : Sacoche (O20, une case de plus, jamais dans l'inventaire), Notice 2 (O21), Clef à Molette (17.4, S5).
    Sacoche = 48, Notice2 = 49, ClefMolette = 50,
    // V0.8.2 (17.4, S6) : Notice LIV, sur le bureau du Bureau L.I.V. ; se lit en main comme les Notices (image Notice_LIV).
    NoticeLiv = 51,
    // V0.8.3 : Notice 3 (V0.8.5 : O22, Hub V). V0.8.4 (Note 01) : plus de Notice 4 (54). V0.8.5 (Note 01) : plus de Statuette (52).
    Notice3 = 53,
    // V0.8.6 (17.4, S7) : Lettre LIV, sur une commode du Bureau SYM ; se lit en main comme la Liste des Sujets (54 : ancienne Notice 4).
    LettreLiv = 54,
    // V0.7.11 (7.9) : Parfum Odorant, acheté au Terminal : il parfume l'acheteur (pas d'objet dans l'inventaire).
    ParfumOdorant = 32,
    // V0.7.11 (7.11 à 7.17) : objets des Super Monticules (O13 à O17), Sac à Os et Notice du Hub II (O18, O19).
    Megaphone = 33, Metronome = 34, SuperBalle = 35, Collier = 36, Lunettes = 37, Notice = 39,
    // V0.7.11 (17.5) : vieux Journaux J1 à J5, dans un monticule de plus de la Zone 1 (5 premières manches).
    Journal1 = 41, Journal2 = 42, Journal3 = 43, Journal4 = 44, Journal5 = 45,
    // V0.6.3 (O4 depuis la V0.7.11) : Canard en Plastique Coloré. Le type réel est CanardColore + nZone (V0.7.11 : 101 : Zone 1,
    // 102 : Zone 2...), ce qui lui donne sa couleur et sa valeur sans rien transmettre de plus sur le réseau.
    CanardColore = 100,
    // V0.6.13 (7.6) : Cloche Décorative en hauteur dans une zone 2+. Le type réel est ClocheZone + nZone (402 : Zone 2...),
    // ce qui lui donne sa valeur (nZone x 50 depuis la V0.7.11) sans rien transmettre de plus.
    ClocheZone = 400,
    // V0.7.11 (7.16) : Sac à Os. Le type réel est SacOs + nombre d'Os qu'il contient (500 : vide, 515 : plein).
    SacOs = 500,
    // Tirage d'un monticule seulement (pas un objet) : Le Réveil en sort.
    Reveil = 99,
}

public class ItemDef
{
    public ItemType type;
    public int terminalId; // ID affiché et tapé au Terminal (0 = pas en vente)
    public string otherId; // ID des "Autres objets" (O1 à O19, J1 à J5), pour /give
    // Noms en français (clés de traduction) ; name et shortName les donnent dans la langue choisie.
    public string frName, frShortName;
    public string name { get => Loc.T(frName); set => frName = value; }
    public string shortName { get => Loc.T(frShortName); set => frShortName = value; }
    public int buyPrice;   // 0 = non achetable au Terminal
    public int sellPrice;
    public Color color;
    public bool inventory = true; // le Téléporteur Inversé et le Parfum Odorant ne se gardent pas dans l'inventaire
    public bool sellable = true;  // V0.7.11 : le Sac à Os ne se vend pas (seuls ses Os se vendent)
}

public static class Items
{
    public const int PostItMaxChars = 20;
    public const float PostItLockSeconds = 2f; // un Post-It ne peut pas être retiré juste après avoir été accroché

    // V0.7.11 (Note 14) : un Canard Coloré par zone (son "palier" est le numéro de la zone où il a été ramassé) : couleur de la Balise
    // du Hub de la zone précédente (le Hub I, bleu, pour les zones 1 et 2). V0.8.5 (Note 02) : valeur 25 + nManche x 25, nManche étant
    // la manche en cours (avant : 25 + (nZone / 2) x 25) ; elle suit la manche, tenue à jour par GameSession (CurrentRound).
    public const int MaxDuckTier = 120;
    public static int CurrentRound = 1;
    public static int ColoredDuckValue => 25 + Mathf.Max(1, CurrentRound) * 25;
    static readonly System.Collections.Generic.Dictionary<int, ItemDef> coloredDucks = new System.Collections.Generic.Dictionary<int, ItemDef>();

    static ItemDef ColoredDuck(int zone)
    {
        if (!coloredDucks.TryGetValue(zone, out var def))
            coloredDucks[zone] = def = new ItemDef
            {
                type = ItemType.CanardColore + zone, otherId = zone == 1 ? "O4" : null, name = "Canard en Plastique Coloré", shortName = "Canard col.",
                buyPrice = 0, color = ColoredDuckTint(zone),
            };
        def.sellPrice = ColoredDuckValue;
        return def;
    }

    // Hub dont la Balise donne sa couleur aux canards colorés de cette zone. V0.8.8 (19, Note 08) : le Hub N, qui ouvre la zone N
    // (zone 1 : bleu, Hub I ; zone 2 : violet, Hub II ; zone 3 : vert ; zone 4 : orange ; zone 5 : cyan), la couleur du flux de la
    // zone (avant : le Hub de la zone précédente, les zones 1 et 2 étaient bleues).
    public static int DuckHub(int zone) => Mathf.Max(1, zone);
    public static bool IsColoredDuck(ItemType type) => type > ItemType.CanardColore && type <= ItemType.CanardColore + MaxDuckTier;
    public static bool IsDuck(ItemType type) => type == ItemType.Canard || IsColoredDuck(type);
    public static int DuckTier(ItemType type) => type - ItemType.CanardColore;
    public static ItemType ColoredDuckOf(int zone) => ItemType.CanardColore + Mathf.Clamp(zone, 1, MaxDuckTier);

    // V0.6.13 (7.6) : une Cloche Décorative en hauteur d'une zone 2+ vaut nZone x 50 (V0.7.11, avant : 75 ; nZone : zone où elle
    // a été récupérée). V0.7.2 : il n'y a plus de Cloche Décorative au sol de la Zone 1.
    public const int MaxBellZone = 55, ZoneBellValue = 50;
    static readonly System.Collections.Generic.Dictionary<int, ItemDef> zoneBells = new System.Collections.Generic.Dictionary<int, ItemDef>();

    static ItemDef ZoneBell(int zone)
    {
        if (!zoneBells.TryGetValue(zone, out var def))
            zoneBells[zone] = def = new ItemDef
            {
                type = ItemType.ClocheZone + zone, name = "Cloche Décorative", shortName = "Cloche",
                buyPrice = 0, sellPrice = zone * ZoneBellValue, color = new Color(0.85f, 0.7f, 0.3f),
            };
        return def;
    }

    public static bool IsZoneBell(ItemType type) => type > ItemType.ClocheZone + 1 && type <= ItemType.ClocheZone + MaxBellZone;
    public static int BellZone(ItemType type) => type - ItemType.ClocheZone;
    public static ItemType ZoneBellOf(int zone) => ItemType.ClocheZone + Mathf.Clamp(zone, 2, MaxBellZone);
    public static bool IsBell(ItemType type) => type == ItemType.ClocheDecorative || IsZoneBell(type);

    static readonly ItemDef[] All =
    {
        // Objets obtenables au Terminal (ID 1 à 7), dans l'ordre du document. V0.6.14 : la Cuisse de Poulet est supprimée ;
        // V0.7.2 : le Chargeur aussi (les ID suivants sont décalés d'un cran) ; V0.7.10 : la Balise Améliorée aussi ;
        // V0.7.11 : la Station Curative et la Boussole aussi ; le Parfum Odorant prend l'ID 5.
        new ItemDef { type = ItemType.Balise, terminalId = 1, name = "Balise", shortName = "Balise", buyPrice = 30, sellPrice = 1, color = new Color(0.3f, 0.6f, 1f) },
        new ItemDef { type = ItemType.PostIt, terminalId = 2, name = "Post-It", shortName = "Post-It", buyPrice = 5, sellPrice = 1, color = new Color(1f, 0.93f, 0.35f) },
        new ItemDef { type = ItemType.Cle, terminalId = 3, name = "Clé", shortName = "Clé", buyPrice = 50, sellPrice = 1, color = new Color(0.55f, 0.8f, 1f) },
        new ItemDef { type = ItemType.Teleporteur, terminalId = 4, name = "Téléporteur", shortName = "Téléport.", buyPrice = 200, sellPrice = 1, color = new Color(1f, 0.7f, 0.15f) },
        new ItemDef { type = ItemType.ParfumOdorant, terminalId = 5, name = "Parfum Odorant", shortName = "Parfum", buyPrice = 50, sellPrice = 1, color = new Color(1f, 0.55f, 0.55f), inventory = false },
        new ItemDef { type = ItemType.Canon, terminalId = 6, name = "Canon", shortName = "Canon", buyPrice = 200, sellPrice = 1, color = new Color(0.9f, 0.2f, 0.2f) },
        new ItemDef { type = ItemType.TeleporteurInverse, terminalId = 7, name = "Téléporteur Inversé", shortName = "Télép. inv.", buyPrice = 300, sellPrice = 0, color = new Color(1f, 0.7f, 0.15f), inventory = false },
        // Autres objets (O1 à O19, V0.7.11) : Hub de départ, monticules, Cloches en hauteur des zones 2+, Super Monticules, Hub II.
        // O1 : Protocole, dans le Hub de départ ; prix de vente 1.
        new ItemDef { type = ItemType.Protocole, otherId = "O1", name = "Protocole", shortName = "Protocole", buyPrice = 0, sellPrice = 1, color = new Color(0.86f, 0.8f, 0.64f) },
        new ItemDef { type = ItemType.Os, otherId = "O2", name = "Os", shortName = "Os", buyPrice = 0, sellPrice = 20, color = new Color(0.93f, 0.9f, 0.8f) },
        new ItemDef { type = ItemType.Canard, otherId = "O3", name = "Canard en Plastique", shortName = "Canard", buyPrice = 0, sellPrice = 30, color = new Color(1f, 0.84f, 0.15f) },
        // O4 : un exemplaire pour /give (celui de la Zone 1) ; ceux des autres zones sont créés à la demande.
        ColoredDuck(1),
        // O5 : la Cloche Décorative (objet en hauteur) ; celle de /give vaut comme une Cloche de la Zone 2 (2 x 50).
        new ItemDef { type = ItemType.ClocheDecorative, otherId = "O5", name = "Cloche Décorative", shortName = "Cloche", buyPrice = 0, sellPrice = 2 * ZoneBellValue, color = new Color(0.85f, 0.7f, 0.3f) },
        // Peluches (O6 à O9, Super Monticules) : leur valeur dépend du quota de la manche où elles sont vendues (SellValue).
        new ItemDef { type = ItemType.PelucheLapin, otherId = "O6", name = "Lapin en peluche", shortName = "Lapin", buyPrice = 0, color = new Color(0.95f, 0.95f, 0.95f) },
        new ItemDef { type = ItemType.PeluchePingouin, otherId = "O7", name = "Pingouin en peluche", shortName = "Pingouin", buyPrice = 0, color = new Color(0.4f, 0.5f, 0.65f) },
        new ItemDef { type = ItemType.PelucheSinge, otherId = "O8", name = "Singe en peluche", shortName = "Singe", buyPrice = 0, color = new Color(0.55f, 0.35f, 0.2f) },
        new ItemDef { type = ItemType.PelucheChat, otherId = "O9", name = "Chat en peluche", shortName = "Chat", buyPrice = 0, color = new Color(0.7f, 0.7f, 0.72f) },
        // O10 à O17 (Super Monticules) : 65 croquettes chacun (V0.7.11).
        new ItemDef { type = ItemType.BouleDisco, otherId = "O10", name = "Boule de Disco", shortName = "Disco", buyPrice = 0, sellPrice = 65, color = new Color(0.85f, 0.6f, 1f) },
        new ItemDef { type = ItemType.Television, otherId = "O11", name = "Télévision", shortName = "Télé", buyPrice = 0, sellPrice = 65, color = new Color(0.55f, 0.5f, 0.45f) },
        new ItemDef { type = ItemType.Trampoline, otherId = "O12", name = "Trampoline", shortName = "Trampo.", buyPrice = 0, sellPrice = 65, color = new Color(0.3f, 0.5f, 1f) },
        new ItemDef { type = ItemType.Megaphone, otherId = "O13", name = "Mégaphone", shortName = "Mégaphone", buyPrice = 0, sellPrice = 65, color = new Color(0.9f, 0.3f, 0.25f) },
        new ItemDef { type = ItemType.Metronome, otherId = "O14", name = "Métronome", shortName = "Métronome", buyPrice = 0, sellPrice = 65, color = new Color(0.55f, 0.35f, 0.2f) },
        new ItemDef { type = ItemType.SuperBalle, otherId = "O15", name = "Super Balle", shortName = "S. Balle", buyPrice = 0, sellPrice = 65, color = new Color(0.6f, 0.38f, 0.2f) },
        new ItemDef { type = ItemType.Collier, otherId = "O16", name = "Collier à Laisse", shortName = "Collier", buyPrice = 0, sellPrice = 65, color = new Color(0.4f, 0.25f, 0.15f) },
        new ItemDef { type = ItemType.Lunettes, otherId = "O17", name = "Lunettes PEACE", shortName = "Lunettes", buyPrice = 0, sellPrice = 65, color = new Color(1f, 0.55f, 0.85f) },
        // O18 : Sac à Os (Hub II), il ne se vend pas (ses Os, si) ; O19 : Notice (Hub II), prix de vente 1.
        new ItemDef { type = ItemType.SacOs, otherId = "O18", name = "Sac à Os", shortName = "Sac à Os", buyPrice = 0, sellPrice = 0, sellable = false, color = new Color(0.55f, 0.42f, 0.28f) },
        new ItemDef { type = ItemType.Notice, otherId = "O19", name = "Notice", shortName = "Notice", buyPrice = 0, sellPrice = 1, color = new Color(0.86f, 0.8f, 0.64f) },
        // V0.7.31 : O20, Sacoche (Hubs III à VI depuis la V0.8.3) : prise, elle ajoute une case à l'inventaire ; O21, Notice 2 (Hub III).
        new ItemDef { type = ItemType.Sacoche, otherId = "O20", name = "Sacoche", shortName = "Sacoche", buyPrice = 0, sellPrice = 0, sellable = false, color = new Color(0.4f, 0.22f, 0.15f), inventory = false },
        new ItemDef { type = ItemType.Notice2, otherId = "O21", name = "Notice 2", shortName = "Notice 2", buyPrice = 0, sellPrice = 1, color = new Color(0.86f, 0.8f, 0.64f) },
        // V0.8.3 : Notice 3. V0.8.4 (Note 01) : la Notice 4 est supprimée. V0.8.5 (Note 01) : la Statuette aussi ; la Notice 3 devient
        // O22 et se trouve au Hub V.
        new ItemDef { type = ItemType.Notice3, otherId = "O22", name = "Notice 3", shortName = "Notice 3", buyPrice = 0, sellPrice = 1, color = new Color(0.86f, 0.8f, 0.64f) },
        // 17.5 : vieux Journaux (Zone 1, 5 premières manches), 15 croquettes chez Rasput.
        new ItemDef { type = ItemType.Journal1, otherId = "J1", name = "Journal", shortName = "Journal", buyPrice = 0, sellPrice = 15, color = new Color(0.8f, 0.7f, 0.5f) },
        new ItemDef { type = ItemType.Journal2, otherId = "J2", name = "Journal", shortName = "Journal", buyPrice = 0, sellPrice = 15, color = new Color(0.8f, 0.7f, 0.5f) },
        new ItemDef { type = ItemType.Journal3, otherId = "J3", name = "Journal", shortName = "Journal", buyPrice = 0, sellPrice = 15, color = new Color(0.8f, 0.7f, 0.5f) },
        new ItemDef { type = ItemType.Journal4, otherId = "J4", name = "Journal", shortName = "Journal", buyPrice = 0, sellPrice = 15, color = new Color(0.8f, 0.7f, 0.5f) },
        new ItemDef { type = ItemType.Journal5, otherId = "J5", name = "Journal", shortName = "Journal", buyPrice = 0, sellPrice = 15, color = new Color(0.8f, 0.7f, 0.5f) },
        // V0.6.14 (15.4) : objets secrets (S1...), obtenables aussi par /give. Ils ne se vendent pas.
        new ItemDef { type = ItemType.CarteMagnetique1, otherId = "S1", name = "Carte Magnétique 1", shortName = "Carte 1", buyPrice = 0, sellPrice = 0, color = new Color(0.85f, 0.88f, 0.9f) },
        new ItemDef { type = ItemType.CarteMagnetique2, otherId = "S2", name = "Carte Magnétique 2", shortName = "Carte 2", buyPrice = 0, sellPrice = 0, color = new Color(0.75f, 0.82f, 0.95f) },
        new ItemDef { type = ItemType.Cassette, otherId = "S3", name = "Cassette", shortName = "Cassette", buyPrice = 0, sellPrice = 0, color = new Color(0.12f, 0.12f, 0.13f) },
        new ItemDef { type = ItemType.ListeSujets, otherId = "S4", name = "Liste des Sujets", shortName = "Liste", buyPrice = 0, sellPrice = 0, color = new Color(0.4f, 0.24f, 0.16f) },
        new ItemDef { type = ItemType.ClefMolette, otherId = "S5", name = "Clef à Molette", shortName = "Clef", buyPrice = 0, sellPrice = 0, color = new Color(0.45f, 0.28f, 0.18f) },
        new ItemDef { type = ItemType.NoticeLiv, otherId = "S6", name = "Notice LIV", shortName = "Notice LIV", buyPrice = 0, sellPrice = 0, color = new Color(0.86f, 0.8f, 0.64f) },
        new ItemDef { type = ItemType.LettreLiv, otherId = "S7", name = "Lettre LIV", shortName = "Lettre LIV", buyPrice = 0, sellPrice = 0, color = new Color(0.4f, 0.24f, 0.16f) },
    };

    // Note 06 du chapitre 7 : une peluche vaut une part du quota de la manche en cours au moment où elle est vendue :
    // 5 % (Lapin), 8 % (Pingouin), 11 % (Singe), 14 % (Chat) (V0.7.11, avant : 4, 8, 12, 16 %).
    static readonly float[] PlushShares = { 0.05f, 0.08f, 0.11f, 0.14f };

    // Valeur de vente d'un objet, avec le quota de la manche en cours (pour les peluches).
    public static int SellValue(ItemType type, int quota)
    {
        if (IsPlush(type)) return Mathf.Max(1, Mathf.RoundToInt(quota * PlushShares[type - ItemType.PelucheLapin]));
        // V0.7.11 (7.16) : vendre le Sac à Os rapporte le prix de chacun de ses Os.
        if (IsBoneBag(type)) return BonesIn(type) * (Get(ItemType.Os)?.sellPrice ?? 0);
        return Get(type)?.sellPrice ?? 0;
    }

    // Apparence d'un objet (à terre, posé ou porté par un Pion) : teinte des lots, couleur des Canards Colorés.
    public static void ApplyLook(Transform visual, ItemType type)
    {
        if (IsColoredDuck(type))
        {
            Material duck = ColoredDuckMaterial(DuckTier(type));
            foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterial = duck;
            return;
        }
    }

    // Texture du canard désaturée (menu "FunGame/Préparer les modèles V0.6.3"), teintée par la couleur du Hub. Le doré est
    // métallique : il ne se confond pas avec le simple canard jaune.
    // V0.7.13 (Note 01) : teinte du canard coloré, la même au sol et dans l'inventaire.
    // V0.7.30 (Note 01) : couleur du Hub de la zone précédente (DuckHub), comme ses particules et son icône.
    // V0.8.7 : couleur du flux de ce Hub (bleu, violet, vert, orange, cyan), la même au sol, dans l'inventaire et sous le Pion Roi des Canards.
    public static Color ColoredDuckTint(int tier) => BeaconNetwork.FluxColor(Beacon.ColorIndex(DuckHub(tier)));

    static Material ColoredDuckMaterial(int tier)
    {
        int colorIndex = Beacon.ColorIndex(DuckHub(tier));
        return GameArt.Lit("CanardFlux" + colorIndex, ColoredDuckTint(tier) * 1.25f, Resources.Load<Texture2D>("Art/DuckGris"), 0.6f);
    }

    public static bool IsPlush(ItemType type) => type >= ItemType.PelucheLapin && type <= ItemType.PelucheChat;
    // V0.7.11 (7.16) : Sac à Os, 15 Os au plus ; au-delà de 5 Os, -4 % de vitesse par Os (40 % au plus).
    public const int BoneBagMax = 15, BoneBagFreeBones = 5;
    public const float BoneBagSlowPerBone = 0.04f, BoneBagMaxSlow = 0.4f;
    public static bool IsBoneBag(ItemType type) => type >= ItemType.SacOs && type <= ItemType.SacOs + BoneBagMax;
    public static int BonesIn(ItemType type) => IsBoneBag(type) ? type - ItemType.SacOs : 0;
    public static ItemType BoneBagOf(int bones) => ItemType.SacOs + Mathf.Clamp(bones, 0, BoneBagMax);
    public static float BoneBagSlow(int bones) => Mathf.Min(BoneBagMaxSlow, Mathf.Max(0, bones - BoneBagFreeBones) * BoneBagSlowPerBone);
    public static bool IsJournal(ItemType type) => type >= ItemType.Journal1 && type <= ItemType.Journal5;
    public static ItemType JournalOf(int index) => ItemType.Journal1 + Mathf.Clamp(index, 0, 4);
    // V0.7.11 : objets qu'on tient entre ses mains pour les lire (Notice, Journaux).
    // V0.7.27 : la Liste des Sujets aussi.
    public static bool IsReadable(ItemType type) => type == ItemType.Notice || type == ItemType.Notice2 || IsJournal(type) || type == ItemType.ListeSujets
        || type == ItemType.NoticeLiv || type == ItemType.Notice3 || type == ItemType.LettreLiv;
    public static bool IsDiscoBall(ItemType type) => type == ItemType.BouleDisco;
    // Objet précieux (peluches, Boule de Disco) : à terre, il scintille de petites particules.
    public static bool IsPrize(ItemType type) => IsPlush(type) || IsDiscoBall(type);

    // Modèle 3D (Resources/Art) d'un objet posé au sol ou porté par un Pion.
    public static string ModelName(ItemType type)
    {
        switch (type)
        {
            case ItemType.Canard: return "DuckSolo";
            case ItemType.Os: return "Os";
            case ItemType.PelucheLapin: return "PelucheLapin";
            case ItemType.PeluchePingouin: return "PeluchePingouin";
            case ItemType.PelucheSinge: return "PelucheSinge";
            case ItemType.PelucheChat: return "PelucheChat";
            case ItemType.Cle: return "Cle";   // pas de modèle importé : construite à la volée (ItemPickup.BuildKey)
            case ItemType.CarteMagnetique1:
            case ItemType.CarteMagnetique2: return "CarteMagnetique";   // construite à la volée (SecretCorpse.BuildCard)
            case ItemType.Television: return "Television";
            case ItemType.Trampoline: return "Trampoline";
            case ItemType.Megaphone: return "Megaphone";
            case ItemType.Metronome: return "Metronome";
            case ItemType.SuperBalle: return "SuperBalle";
            case ItemType.Collier: return "Collier";
            case ItemType.Lunettes: return "Lunettes";
            case ItemType.Cassette: return "Cassette";
            default:
                if (IsBell(type)) return "ClocheDecorative";
                if (IsDiscoBall(type)) return "BouleDisco";
                if (IsColoredDuck(type)) return "DuckSolo";
                if (IsJournal(type)) return "Journal";
                if (IsBoneBag(type)) return "SacOs";
                return "Croquette";
        }
    }

    // Note 05 du chapitre 14 (V0.5.1) : la monnaie est la croquette (ce ne sont plus des golds). "1 croquette", "30 croquettes".
    public static string Price(int amount) => Loc.Price(amount);

    // Tableau des monticules (chapitre 9, V0.7.11 : le même pour toutes les zones) : objet trouvé et chance d'obtention.
    // ItemType.Reveil n'est pas un objet : l'entité Le Réveil sort du monticule.
    static readonly (ItemType type, float chance)[] Loot = { (ItemType.Os, 0.8f), (ItemType.Canard, 0.1f), (ItemType.CanardColore, 0.05f), (ItemType.Reveil, 0.05f) };

    static (ItemType type, float chance)[] MoundLoot(int zone) => Loot;
    // Le Canard Coloré d'un tableau est celui de la zone du monticule.
    static ItemType InZone(ItemType type, int zone) => type == ItemType.CanardColore ? ColoredDuckOf(zone) : type;

    public static ItemType RollMound(System.Random rnd, int zone)
    {
        var loot = MoundLoot(zone);
        double roll = rnd.NextDouble();
        foreach (var (type, chance) in loot)
        {
            if (roll < chance) return InZone(type, zone);
            roll -= chance;
        }
        return loot[loot.Length - 1].type;
    }

    // Valeur moyenne d'un monticule de cette zone, en centièmes de croquette (sert à en générer assez pour le quota).
    // En nombres entiers : même résultat sur toutes les plateformes.
    public static int MoundValueCents(int zone)
    {
        int v = 0;
        foreach (var (type, chance) in MoundLoot(zone)) v += (Get(InZone(type, zone))?.sellPrice ?? 0) * Mathf.RoundToInt(chance * 100f);
        return v;
    }

    // V0.7 (Note 08 du chapitre 3.4) : à la mort, tout l'inventaire tombe à terre, sauf les objets détruits : Balises,
    // Téléporteur, Canon et Post-It (V0.7.2 : plus de Chargeur ; V0.7.10 : plus de Balise Améliorée). Les objets qui se posent
    // (Télévision, Trampoline, Cloche, peluches, Boule de Disco, canards, Protocole, Métronome, Super Balle, Sac à Os, Notice,
    // Journaux) sont posés près du corps ; les autres tombent au sol (LeftOnDeath).
    public static bool DestroyedOnDeath(ItemType type) =>
        type == ItemType.Balise || type == ItemType.Teleporteur || type == ItemType.Canon || type == ItemType.PostIt;

    // Le Pion peut voler dans l'inventaire un objet des monticules (Os, canards). V0.7.29 (8.12) : et le Collier à Laisse (le Pion
    // qui le vole le détruit et devient un Pion Dominateur).
    public static bool Stealable(ItemType type) => type == ItemType.Os || IsDuck(type) || type == ItemType.Collier;

    public static bool LeftOnDeath(ItemType type) => type != ItemType.None && Get(type) != null && !DestroyedOnDeath(type) && !IsPlaceable(type);
    public static bool IsSecret(ItemType type) => type == ItemType.CarteMagnetique1 || type == ItemType.CarteMagnetique2 || type == ItemType.Cassette
        || type == ItemType.ListeSujets || type == ItemType.ClefMolette || type == ItemType.NoticeLiv || type == ItemType.LettreLiv;

    public static ItemDef Get(ItemType type)
    {
        if (IsColoredDuck(type)) return ColoredDuck(DuckTier(type));
        if (IsZoneBell(type)) return ZoneBell(BellZone(type));
        if (IsBoneBag(type)) type = ItemType.SacOs;
        foreach (var d in All) if (d.type == type) return d;
        return null;
    }

    public static ItemDef Get(int id) => Get((ItemType)id);

    public static ItemDef ByTerminalId(int id)
    {
        foreach (var d in All) if (d.terminalId > 0 && d.terminalId == id) return d;
        return null;
    }

    // ID du Terminal ("1" à "9") ou des autres objets ("O1" à "O12"), sans tenir compte de la casse. Un zéro tapé à la place
    // de la lettre O ("04") désigne aussi un autre objet : les ID du Terminal ne commencent jamais par 0.
    public static ItemDef ByAnyId(string id)
    {
        id = id.Trim();
        if (id.Length > 1 && id[0] == '0') id = "O" + id.Substring(1);
        if (int.TryParse(id, out int n)) return ByTerminalId(n);
        foreach (var d in All)
            if (d.otherId != null && string.Equals(d.otherId, id, System.StringComparison.OrdinalIgnoreCase)) return d;
        return null;
    }

    // Télévision, Trampoline et Cloche Décorative : posés au sol à la manière d'une Balise, Hub compris.
    public static bool IsUnique(ItemType type) => type == ItemType.Television || type == ItemType.Trampoline || IsBell(type);
    // Posés au sol comme une Balise, Hub compris : objets uniques, peluches et boules à facettes (V0.6.1), canards (V0.6.3).
    // V0.7.11 : Métronome, Super Balle, Sac à Os, Notice et Journaux aussi (pas le Mégaphone, le Collier ni les Lunettes).
    public static bool IsPlaceable(ItemType type) => IsUnique(type) || IsPlush(type) || IsDiscoBall(type) || IsDuck(type) || type == ItemType.Protocole
        || type == ItemType.Metronome || type == ItemType.SuperBalle || IsBoneBag(type) || IsReadable(type) || type == ItemType.Cassette || type == ItemType.ClefMolette
;

    // Ils se balancent près d'une Boule de Disco posée.
    public static bool Dances(ItemType type) => IsDuck(type) || IsPlush(type);

    public static System.Collections.Generic.IEnumerable<ItemDef> Buyable()
    {
        foreach (var d in All) if (d.buyPrice > 0) yield return d;
    }
}
