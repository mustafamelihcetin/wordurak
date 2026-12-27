namespace Wordurak.Core;

public enum Verdict
{
    Right,
    Blank,

    /// <summary>Türkçesi yakın başka bir kelime: yanlış değil ama aranan bu değil.</summary>
    Similar,
    Wrong,
}

public enum MarkKind
{
    Right,
    Wrong,

    /// <summary>Burada yazılmamış bir harf var; hangi harf olduğu söylenmez.</summary>
    Missing,
}

public readonly record struct LetterMark(char Letter, MarkKind Kind);

/// <summary>Yazılan yanıtın denetimi: doğru mu, değilse nesi yanlış.</summary>
public sealed record AnswerCheck(Verdict Verdict, string Message, IReadOnlyList<LetterMark> Marks)
{
    public static AnswerCheck Run(WordBook book, Exercise exercise, string typed)
    {
        typed = Normalize(typed);
        if (typed.Length == 0)
            return new(Verdict.Blank, "", []);

        var accepted = WithVariants(book, exercise.Answer).ToList();
        if (accepted.Contains(typed))
            return new(Verdict.Right, "", []);

        // Eş sorulurken aranan kelimenin kendisi değildir; benzerleri de konu dışıdır.
        if (!exercise.AsksPair && exercise.Kind == ExerciseKind.Type)
        {
            var similar = exercise.Word.Similar.Select(book.Find).OfType<Word>()
                .Any(w => w.Forms.SelectMany(f => WithVariants(book, f)).Contains(typed));
            if (similar)
                return new(Verdict.Similar, $"Bu da olabilir; aradığım {Distinguish(accepted[0], typed)}.", []);
        }

        if (exercise.Kind == ExerciseKind.Build)
        {
            return new(Verdict.Wrong, "Sırası karışmış.",
                [.. typed.Zip(accepted[0], (t, a) => new LetterMark(t, t == a ? MarkKind.Right : MarkKind.Wrong))]);
        }

        IEnumerable<string> forms = exercise.AsksPair ? [exercise.Word.Pair!.Hint ?? ""] : exercise.Word.Forms;
        if (forms.SelectMany(f => WithVariants(book, f)).Contains(typed))
        {
            return new(Verdict.Wrong, exercise.Gap is null
                ? "Kelime doğru, burada yalın hâli gerekiyor."
                : "Kelime doğru, bu cümlede biçimi değişiyor.", []);
        }

        return Compare(typed, accepted.MinBy(a => Distances(typed, a)[typed.Length, a.Length])!);
    }

    /// <summary>Büyük-küçük harf, çevredeki boşluk ve sondaki noktalama önemsizdir; Türkçe klavyenin ı ve İ'si i sayılır.</summary>
    public static string Normalize(string text) => text
        .Replace('I', 'i').Replace('İ', 'i').Replace('ı', 'i')
        .ToLowerInvariant()
        .TrimEnd(' ', '.', ',', ';', ':', '!', '?', '…')
        .Trim();

    private static IEnumerable<string> WithVariants(WordBook book, string text)
    {
        text = Normalize(text);
        return book.Variants.GetValueOrDefault(text, []).Prepend(text);
    }

    private static AnswerCheck Compare(string typed, string answer)
    {
        var distances = Distances(typed, answer);
        var distance = distances[typed.Length, answer.Length];
        var sameLetters = typed.Order().SequenceEqual(answer.Order());

        // Yarısı tutmuyorsa harf harf göstermek yol göstermez; "on" ile "in" de bir harf değil, başka kelimedir.
        if (!sameLetters && distance * 2 >= answer.Length)
            return new(Verdict.Wrong, "Bu değil.", []);

        var marks = Align(typed, answer, distances);
        var message = sameLetters ? "Sırası karışmış."
            : distance == 1 && typed.Length < answer.Length ? "Bir harf eksik."
            : distance == 1 && typed.Length > answer.Length ? "Bir harf fazla."
            : distance == 1 ? "Bir harf yanlış."
            : marks.All(m => m.Kind != MarkKind.Wrong) ? "Birkaç harf eksik."
            : "Birkaç harf farklı.";
        return new(Verdict.Wrong, message, marks);
    }

    /// <summary>Düzenleme uzaklığı tablosu; yan yana iki harfin yer değiştirmesi tek hata sayılır.</summary>
    private static int[,] Distances(string typed, string answer)
    {
        var d = new int[typed.Length + 1, answer.Length + 1];
        for (var i = 0; i <= typed.Length; i++)
        {
            for (var j = 0; j <= answer.Length; j++)
            {
                if (i == 0 || j == 0)
                {
                    d[i, j] = i + j;
                    continue;
                }
                var change = typed[i - 1] == answer[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(d[i - 1, j - 1] + change, Math.Min(d[i - 1, j], d[i, j - 1]) + 1);
                if (IsSwap(typed, answer, i, j))
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        }
        return d;
    }

    /// <summary>Tabloyu sondan başa izleyip her harfin doğru, yanlış ya da eksik olduğunu çıkarır.</summary>
    private static List<LetterMark> Align(string typed, string answer, int[,] d)
    {
        var marks = new List<LetterMark>();
        var (i, j) = (typed.Length, answer.Length);
        while (i > 0 || j > 0)
        {
            if (i > 0 && j > 0 && typed[i - 1] == answer[j - 1] && d[i, j] == d[i - 1, j - 1])
            {
                marks.Add(new(typed[--i], MarkKind.Right));
                j--;
            }
            else if (IsSwap(typed, answer, i, j) && d[i, j] == d[i - 2, j - 2] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
                marks.Add(new(typed[--i], MarkKind.Wrong));
                j -= 2;
            }
            else if (i > 0 && j > 0 && d[i, j] == d[i - 1, j - 1] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
                j--;
            }
            else if (i > 0 && d[i, j] == d[i - 1, j] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
            }
            else
            {
                marks.Add(new('_', MarkKind.Missing));
                j--;
            }
        }
        marks.Reverse();
        return marks;
    }

    private static bool IsSwap(string typed, string answer, int i, int j) =>
        i > 1 && j > 1 && typed[i - 1] == answer[j - 2] && typed[i - 2] == answer[j - 1] && typed[i - 1] != typed[i - 2];

    /// <summary>Yanıtın yazılandan ayrıldığı yere kadarki başını verir; çoğunlukla tek harftir.</summary>
    private static string Distinguish(string answer, string typed)
    {
        // previous ve previously gibi: ayıran baş, yanıtın neredeyse tamamı olurdu.
        if (typed.StartsWith(answer, StringComparison.Ordinal))
            return "daha kısa";
        if (answer.StartsWith(typed, StringComparison.Ordinal))
            return "daha uzun";

        var length = 1;
        while (length < answer.Length && typed.StartsWith(answer[..length], StringComparison.Ordinal))
            length++;
        return $"{answer[..length]}… ile başlıyor";
    }
}
