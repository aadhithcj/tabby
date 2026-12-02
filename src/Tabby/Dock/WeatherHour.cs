using System;

namespace Tabby.Dock;

public sealed record WeatherHour(DateTime Time, double Temp, int Code, int Rain, bool Day);
