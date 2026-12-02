using System;

namespace Tabby.Dock;

public sealed record WeatherDay(DateTime Date, double Min, double Max, int Code, int Rain);
