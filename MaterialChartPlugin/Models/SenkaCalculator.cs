using System;
using System.Collections.Generic;
using System.Linq;

namespace MaterialChartPlugin.Models
{
	public static class SenkaCalculator
	{
		public static IReadOnlyList<ChartPoint> CreateSeries(IEnumerable<SenkaEvent> history, DateTimeOffset now, TimeSpan period)
		{
			var entries = history.Where(e => e.Time <= now).OrderBy(e => e.Time).ToArray();
			if (entries.Length == 0) return Array.Empty<ChartPoint>();

			var normal = new Dictionary<DateTime, double>();
			var special = new Dictionary<DateTime, long>();
			var experience = new Dictionary<int, long>();
			var points = new List<ChartPoint>();
			var first = SenkaLog.ToJapanTime(entries[0].Time);
			var month = SenkaLog.OperationMonth(first, 22);
			double carry = 0;

			double Current() => carry + normal.GetValueOrDefault(month) + special.GetValueOrDefault(month);
			void AddPoint(DateTimeOffset time, double value) => points.Add(new ChartPoint(time.LocalDateTime, value));
			DateTimeOffset Cutoff(DateTime operationMonth) => new DateTimeOffset(operationMonth.AddMonths(1).AddDays(-1).AddHours(22), TimeSpan.FromHours(9));
			void Advance(DateTimeOffset until)
			{
				while (Cutoff(month) <= until)
				{
					var cutoff = Cutoff(month);
					AddPoint(cutoff, Current());
					var previous = month;
					month = month.AddMonths(1);
					carry = month.Month == 1 ? 0 : experience.GetValueOrDefault(month.Year) / 50000.0 + special.GetValueOrDefault(previous) / 35.0;
					AddPoint(cutoff, Current());
				}
			}

			AddPoint(entries[0].Time, 0);
			foreach (var entry in entries)
			{
				Advance(entry.Time);
				var local = SenkaLog.ToJapanTime(entry.Time);
				AddPoint(entry.Time, Current());
				switch (entry.Kind)
				{
					case SenkaEventKind.BattleExperience:
						normal[month] = normal.GetValueOrDefault(month) + entry.Value / 7000.0;
						experience[local.Year] = experience.GetValueOrDefault(local.Year) + entry.Value;
						break;
					case SenkaEventKind.ExtraOperation:
						normal[month] = normal.GetValueOrDefault(month) + entry.Value;
						break;
					case SenkaEventKind.Special:
						var specialMonth = SenkaLog.OperationMonth(local, 14);
						special[specialMonth] = special.GetValueOrDefault(specialMonth) + entry.Value;
						break;
					case SenkaEventKind.OtherExperience:
						experience[local.Year] = experience.GetValueOrDefault(local.Year) + entry.Value;
						break;
					default:
						throw new ArgumentOutOfRangeException(nameof(entry.Kind));
				}
				AddPoint(entry.Time, Current());
			}
			Advance(now);
			AddPoint(now, Current());

			var start = now.LocalDateTime - period;
			var firstVisible = points.FindIndex(point => point.X >= start);
			if (firstVisible > 1) points.RemoveRange(0, firstVisible - 1);
			return points;
		}
	}
}
