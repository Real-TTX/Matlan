using MatLan.Services.Learning;

namespace MatLan.Tests;

/// <summary>When a word comes back.</summary>
public sealed class SchedulerTests
{
    [Fact]
    public void A_better_first_answer_brings_the_word_back_later()
    {
        var days = new[] { Grade.Again, Grade.Hard, Grade.Good, Grade.Easy }.Select(g => Scheduler.Interval(Scheduler.First(g))).ToList();
        Assert.Equal([1, 1, 3, 16], days);
    }

    [Fact]
    public void Known_words_come_ever_less_often_up_to_a_year()
    {
        var memory = Scheduler.First(Grade.Good);
        var last = 0.0;
        for (var i = 0; i < 12; i++)
        {
            var days = Scheduler.Interval(memory);
            Assert.True(days > last || days == Scheduler.MaxDays, $"{days} after {last}");
            last = days;
            memory = Scheduler.Next(memory, Grade.Good, days);
        }

        Assert.Equal(Scheduler.MaxDays, last);
    }

    [Fact]
    public void A_forgotten_word_comes_back_soon_and_is_harder_from_then_on()
    {
        var firm = new Memory(60, 5);
        var forgotten = Scheduler.Next(firm, Grade.Again, 60);
        Assert.True(forgotten.Stability < 10);
        Assert.True(forgotten.Difficulty > firm.Difficulty);
        Assert.InRange(Scheduler.Interval(forgotten), 1, 10);
    }

    [Theory]
    [InlineData(Grade.Again)]
    [InlineData(Grade.Hard)]
    [InlineData(Grade.Good)]
    [InlineData(Grade.Easy)]
    public void The_numbers_stay_in_their_bounds_whatever_comes_in(Grade grade)
    {
        var memory = Scheduler.First(grade);
        foreach (var days in new[] { 0, 0, 1, 400, -3, 5, 10000, 0 })
        {
            memory = Scheduler.Next(memory, grade, days);
            Assert.InRange(memory.Stability, 0.1, 36500);
            Assert.InRange(memory.Difficulty, 1, 10);
            Assert.InRange(Scheduler.Interval(memory), 1, Scheduler.MaxDays);
        }
    }

    [Fact]
    public void The_recall_is_90_percent_on_the_day_the_word_comes_back()
        => Assert.Equal(Scheduler.Retention, Scheduler.Recall(12, 12), 3);

    [Theory]
    [InlineData(0, false, null, true, Grade.Good)]
    [InlineData(0, true, null, false, Grade.Hard)]
    [InlineData(1, false, null, true, Grade.Hard)]
    [InlineData(1, false, null, false, Grade.Again)]
    [InlineData(3, false, null, true, Grade.Again)]
    [InlineData(2, false, 4, false, Grade.Easy)]
    [InlineData(0, false, 9, false, Grade.Good)]
    public void The_grade_of_an_answer(int mistakes, bool almost, int? self, bool isNew, Grade expected)
        => Assert.Equal(expected, StudyService.GradeOf(new StudyResult(Guid.NewGuid(), 1, mistakes, almost, self, 0, DateTime.UtcNow), isNew));

    [Fact]
    public void The_streak_counts_the_days_in_a_row_up_to_today_or_yesterday()
    {
        var today = new DateOnly(2026, 3, 1);
        DateOnly[] Days(params int[] back) => [.. back.Select(b => today.AddDays(-b))];
        Assert.Equal(0, StudyService.Streak([], today));
        Assert.Equal(3, StudyService.Streak(Days(0, 1, 2, 4), today));
        Assert.Equal(2, StudyService.Streak(Days(1, 2, 5), today));
        Assert.Equal(0, StudyService.Streak(Days(2, 3), today));
    }

    [Fact]
    public void Much_to_repeat_leaves_room_for_few_new_words()
    {
        Assert.Equal(8, StudyService.NewPerDay(20, 0));
        Assert.Equal(2, StudyService.NewPerDay(20, 25));
        Assert.Equal(4, StudyService.NewPerDay(10, 0));
    }
}
