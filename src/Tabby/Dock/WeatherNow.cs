using System;
using System.Collections.Generic;

namespace Tabby.Dock;

public sealed record WeatherNow(string Place, double Temp, double Feels, int Code, bool Day, int Humidity, double Wind, IReadOnlyList<WeatherHour> Hours, IReadOnlyList<WeatherDay> Days, DateTime Fetched, string Units);
