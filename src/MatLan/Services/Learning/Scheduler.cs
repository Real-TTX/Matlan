namespace MatLan.Services.Learning;

/// <summary>How well a word went: the four grades of the scheduler.</summary>
public enum Grade
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4,
}

/// <summary>What the scheduler remembers about a word: after how many days it is still known with 90 % (stability) and how hard it is for this person (1 to 10).</summary>
public readonly record struct Memory(double Stability, double Difficulty);

/// <summary>
/// When a word comes back: the open FSRS algorithm (version 5, its published default weights). Every answer updates the two numbers of the memory model; the next date is the
/// day on which the word would be known with a probability of 90 %. No state, no clock: everything comes in as an argument.
/// </summary>
public static class Scheduler
{
    /// <summary>The probability of still knowing the word on the day it is asked again.</summary>
    public const double Retention = 0.9;

    public const double MaxDays = 365;

    private const double Decay = -0.5;
    private const double Factor = 19.0 / 81.0;

    private static readonly double[] W =
    [
        0.40255, 1.18385, 3.173, 15.69105, 7.1949, 0.5345, 1.4604, 0.0046, 1.54575, 0.1192, 1.01925, 1.9395, 0.11, 0.29605, 2.2698, 0.2315, 2.9898, 0.51655, 0.6621,
    ];

    /// <summary>The first answer to a new word.</summary>
    public static Memory First(Grade grade) => new(Math.Max(W[(int)grade - 1], 0.1), FirstDifficulty(grade));

    /// <summary>A later answer, <paramref name="days"/> after the last one.</summary>
    public static Memory Next(Memory memory, Grade grade, double days)
    {
        if (memory.Stability <= 0)
        {
            return First(grade);
        }

        days = Math.Max(days, 0);
        var difficulty = NextDifficulty(memory.Difficulty, grade);
        double stability;
        if (days < 0.5)
        {
            // asked again on the same day: little is learned about the long run
            stability = memory.Stability * Math.Exp(W[17] * ((int)grade - 3 + W[18]));
        }
        else
        {
            var recall = Recall(memory.Stability, days);
            stability = grade == Grade.Again
                ? Math.Min(memory.Stability, W[11] * Math.Pow(memory.Difficulty, -W[12]) * (Math.Pow(memory.Stability + 1, W[13]) - 1) * Math.Exp(W[14] * (1 - recall)))
                : memory.Stability * (1 + (Math.Exp(W[8]) * (11 - memory.Difficulty) * Math.Pow(memory.Stability, -W[9]) * (Math.Exp(W[10] * (1 - recall)) - 1)
                    * (grade == Grade.Hard ? W[15] : 1) * (grade == Grade.Easy ? W[16] : 1)));
        }

        return new Memory(Math.Clamp(stability, 0.1, 36500), difficulty);
    }

    /// <summary>How likely the word is still known after so many days.</summary>
    public static double Recall(double stability, double days) => Math.Pow(1 + (Factor * days / stability), Decay);

    /// <summary>The days until the word is asked again, at least one: a forgotten word was repeated in its session until it was right.</summary>
    public static double Interval(Memory memory)
    {
        var days = memory.Stability / Factor * (Math.Pow(Retention, 1 / Decay) - 1);
        return Math.Clamp(Math.Round(days), 1, MaxDays);
    }

    private static double FirstDifficulty(Grade grade) => Math.Clamp(W[4] - Math.Exp(W[5] * ((int)grade - 1)) + 1, 1, 10);

    private static double NextDifficulty(double difficulty, Grade grade)
    {
        var damped = difficulty + (-W[6] * ((int)grade - 3) * (10 - difficulty) / 9);
        return Math.Clamp((W[7] * FirstDifficulty(Grade.Easy)) + ((1 - W[7]) * damped), 1, 10);
    }
}

/// <summary>How firmly a word sits, for the bars and colours of the pages and for the kind of exercise.</summary>
public enum Strength
{
    /// <summary>Never learned.</summary>
    New = 0,

    /// <summary>Just met: it holds for less than five days.</summary>
    Fresh = 1,

    /// <summary>On the way: it holds for less than three weeks.</summary>
    Growing = 2,

    /// <summary>It sits: three weeks and more.</summary>
    Strong = 3,
}

public static class Strengths
{
    public const double GrowingDays = 5;
    public const double StrongDays = 21;

    public static Strength Of(double stability) => stability <= 0 ? Strength.New : stability < GrowingDays ? Strength.Fresh : stability < StrongDays ? Strength.Growing : Strength.Strong;
}
