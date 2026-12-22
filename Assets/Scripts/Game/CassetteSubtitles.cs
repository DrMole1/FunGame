// Sous-titres de la Cassette (17.4, S3), dans la langue de l'enregistrement entendu : Cassette_FR_UPD (français) ou
// Cassette_EN_UPD (anglais, pour les autres langues). Chaque phrase s'affiche de son début à celui de la suivante (temps en
// secondes depuis le début du son, relevés sur les pauses de la voix) ; la dernière reste un instant après la fin de la voix.
public static class CassetteSubtitles
{
    struct Cue
    {
        public float start, end;
        public string text;
        public Cue(float start, float end, string text) { this.start = start; this.end = end; this.text = text; }
    }

    const float Linger = 0.8f;

    static readonly Cue[] Fr =
    {
        new Cue(0.05f, 3.09f, "Enregistrement du 23 février 1985."),
        new Cue(3.65f, 5.36f, "Rapport d'expérience numéro 113."),
        new Cue(6.30f, 7.94f, "Les sujets ne donnent plus signe de vie."),
        new Cue(8.47f, 10.79f, "Malheureusement, les résultats ne sont pas satisfaisants."),
        new Cue(11.15f, 14.16f, "Aucun mécanisme inconscient de soumission ne s'est déclenché."),
        new Cue(14.37f, 17.94f, "Les sujets n'ont pas été réceptifs vis-à-vis des stimuli neutres étudiés,"),
        new Cue(18.10f, 21.86f, "et ont montré des signes de résistance tout le long du processus d'apprentissage,"),
        new Cue(21.97f, 23.29f, "au cours de ces dernières semaines."),
        new Cue(23.57f, 24.83f, "... Tous les protocoles ont échoué."),
        new Cue(25.10f, 25.77f, "C'est..."),
        new Cue(26.07f, 29.57f, "c'est avec beaucoup de regret que je compte annoncer le bilan à mes supérieurs."),
        new Cue(30.29f, 31.83f, "Sergei ne va pas être content."),
        new Cue(32.04f, 34.20f, "Il a mis beaucoup de sa personne dans ce projet."),
        new Cue(34.88f, 36.94f, "J'espère qu'il ne prendra pas mal la nouvelle."),
    };

    static readonly Cue[] En =
    {
        new Cue(0.05f, 3.85f, "Recording dated February 23, 1985."),
        new Cue(4.18f, 7.78f, "Experiment Report Number 113."),
        new Cue(8.10f, 9.97f, "Subjects are no longer responding."),
        new Cue(10.21f, 14.09f, "Unfortunately, the results have been unsatisfactory."),
        new Cue(14.37f, 17.42f, "No unconscious submission mechanism has been triggered."),
        new Cue(17.59f, 23.96f, "The subjects have shown no receptiveness to the neutral stimuli under study"),
        new Cue(24.24f, 29.19f, "and have displayed signs of resistance throughout the learning process over the past few weeks."),
        new Cue(29.46f, 31.18f, "... All protocols have failed."),
        new Cue(31.46f, 32.09f, "It is..."),
        new Cue(32.86f, 37.30f, "it's with great regret that I'll have to report the findings to my superiors."),
        new Cue(37.44f, 39.34f, "Sergei is not going to be pleased."),
        new Cue(39.49f, 42.88f, "He has invested a great deal of himself in this project."),
        new Cue(43.32f, 45.44f, "I hope he won't take the news too badly."),
    };

    // Phrase à afficher 'time' secondes après le début de l'enregistrement (null : aucune).
    public static string At(bool french, float time)
    {
        Cue[] cues = french ? Fr : En;
        for (int i = cues.Length - 1; i >= 0; i--)
        {
            if (time < cues[i].start) continue;
            float until = i + 1 < cues.Length ? cues[i + 1].start : cues[i].end + Linger;
            return time < until ? cues[i].text : null;
        }
        return null;
    }
}
