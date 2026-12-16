using System.Text;

// V0.7.27 (17.4, S4) : Liste des Sujets. Une vieille feuille abîmée scotchée sur une plaque de métal rouillée (le modèle du Protocole),
// posée dans un casier du Vestiaire en début de partie. Tenue en main, on lit à la première personne la liste manuscrite des sujets
// de l'expérience 113, dans la langue du joueur (noms transcrits, sexe, âge, métier, M / F et FL traduits : Note 16).
// V0.7.30 (Note 04) : plus de tiret ni de ligne "Dangerosité modérée." ; Tatiana et Piotr passent avant Eduard ; Stanislav et
// Marina sont "Complice du groupuscule FL.". Chaque sujet tient sur deux lignes (la seconde en retrait) pour ne pas dépasser de
// la page, dans aucune langue.
// V0.8.9 (Note 03) : Vadim Nikolaïevitch Fiodorov (46 ans) et Anastasia Yaroslavovna Fiodorova (42 ans) remplacent Krylov et Tatiana.
public static class SubjectList
{
    // Nom (fr, en, es, ru), femme, âge, métier (fr, en, es, ru).
    struct Subject
    {
        public string[] name, job;
        public bool woman, accomplice;
        public int age;
    }

    static Subject S(string fr, string en, string ru, bool woman, int age, string jobFr, string jobEn, string jobEs, string jobRu, bool accomplice = false) =>
        new Subject { name = new[] { fr, en, en, ru }, job = new[] { jobFr, jobEn, jobEs, jobRu }, woman = woman, age = age, accomplice = accomplice };

    static readonly Subject[] Subjects =
    {
        S("Ivan Nikolaïevitch Zaitsev", "Ivan Nikolayevich Zaitsev", "Иван Николаевич Зайцев", false, 33, "Professeur", "Professor", "Profesor", "Профессор"),
        S("Nina Pavlovna Titova", "Nina Pavlovna Titova", "Нина Павловна Титова", true, 29, "Historien chercheur", "Research historian", "Historiadora investigadora", "Историк-исследователь"),
        S("Stepan Dmitrievitch Titov", "Stepan Dmitrievich Titov", "Степан Дмитриевич Титов", false, 33, "Linguiste", "Linguist", "Lingüista", "Лингвист"),
        S("Vadim Nikolaïevitch Fiodorov", "Vadim Nikolayevich Fyodorov", "Вадим Николаевич Фёдоров", false, 46, "Anthropologue", "Anthropologist", "Antropólogo", "Антрополог"),
        S("Anastasia Yaroslavovna Fiodorova", "Anastasia Yaroslavovna Fyodorova", "Анастасия Ярославовна Фёдорова", true, 42, "Professeur", "Professor", "Profesora", "Профессор"),
        S("Piotr Ivanovitch Belinsky", "Pyotr Ivanovich Belinsky", "Пётр Иванович Белинский", false, 75, "Philosophe", "Philosopher", "Filósofo", "Философ"),
        S("Eduard Mikhaïlovitch Frolov", "Eduard Mikhailovich Frolov", "Эдуард Михайлович Фролов", false, 26, "Étudiant", "Student", "Estudiante", "Студент"),
        S("Stanislav Vassilievitch Kiselev", "Stanislav Vasilyevich Kiselev", "Станислав Васильевич Киселёв", false, 25, "Étudiant", "Student", "Estudiante", "Студент", true),
        S("Marina Dmitrievna Kozlova", "Marina Dmitrievna Kozlova", "Марина Дмитриевна Козлова", true, 33, "Sociologue", "Sociologist", "Socióloga", "Социолог", true),
    };

    static int Index(Lang lang) => lang == Lang.Fr ? 0 : lang == Lang.Es ? 2 : lang == Lang.Ru ? 3 : 1;

    // Note 16 : M (masculin), F (féminin) et FL (Front Libérateur), traduits.
    static string Sex(bool woman, Lang lang)
    {
        switch (lang)
        {
            case Lang.Es: return woman ? "M" : "H";
            case Lang.Ru: return woman ? "Ж" : "М";
            default: return woman ? "F" : "M";
        }
    }

    static string Age(int age, Lang lang)
    {
        switch (lang)
        {
            case Lang.Fr: return age + " ans";
            case Lang.Es: return age + " años";
            case Lang.Ru:
                int last = age % 10, tens = age % 100;
                return age + (tens >= 11 && tens <= 14 ? " лет" : last == 1 ? " год" : last >= 2 && last <= 4 ? " года" : " лет");
            default: return age + " years old";
        }
    }

    static string Supporter(bool woman, bool accomplice, Lang lang)
    {
        if (accomplice)
            switch (lang)
            {
                case Lang.Fr: return "Complice du groupuscule FL.";
                case Lang.Es: return "Cómplice del grupúsculo FL.";
                case Lang.Ru: return (woman ? "Пособница" : "Пособник") + " группировки ОФ.";
                default: return "Accomplice of the LF splinter group.";
            }
        switch (lang)
        {
            case Lang.Fr: return "Partisan du groupuscule FL.";
            case Lang.Es: return (woman ? "Partidaria" : "Partidario") + " del grupúsculo FL.";
            case Lang.Ru: return (woman ? "Сторонница" : "Сторонник") + " группировки ОФ.";
            default: return "Supporter of the LF splinter group.";
        }
    }

    static string Title(Lang lang)
    {
        switch (lang)
        {
            case Lang.Fr: return "Expérience 113. Sujets testés.";
            case Lang.Es: return "Experimento 113. Sujetos evaluados.";
            case Lang.Ru: return "Эксперимент 113. Испытуемые.";
            default: return "Experiment 113. Subjects tested.";
        }
    }

    // Deux lignes par sujet : "Nom - M - 33 ans -", puis le métier et le groupuscule (en retrait).
    public static string Text()
    {
        Lang lang = Loc.Current;
        int i = Index(lang);
        var sb = new StringBuilder();
        sb.Append(Title(lang)).Append('\n');
        foreach (var s in Subjects)
        {
            sb.Append('\n').Append(s.name[i]).Append(" - ").Append(Sex(s.woman, lang)).Append(" - ").Append(Age(s.age, lang)).Append(" -");
            sb.Append("\n   ").Append(s.job[i]).Append(" - ").Append(Supporter(s.woman, s.accomplice, lang));
        }
        return sb.ToString();
    }
}
