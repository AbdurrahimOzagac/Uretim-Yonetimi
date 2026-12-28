/// <summary>
/// Tek bir sanal makine: üretir, ısınır, ara sıra kısa süre durur ve arızalanır.
/// Yalnızca davranışı hesaplar; mesaj göndermek VirtualDevice'ın işidir.
/// </summary>
public class Machine(string deviceId, string code, string name, long counter)
{
    public const string Running = "calisiyor", Idle = "bosta", Fault = "ariza";
    private const double Ambient = 24;
    private static readonly string[] FaultCodes = ["ASIRI-ISINMA", "YAG-BASINCI", "PARCA-SIKISMASI", "MOTOR-AKIMI"];

    private readonly Random _random = new();
    private readonly double _workingTemperature = 52 + Random.Shared.NextDouble() * 14;
    private readonly double _workingCurrent = 9 + Random.Shared.NextDouble() * 8;
    private double _partProgress;
    private double _pauseLeft;
    private double _faultLeft;      // sonsuz: düğmeyle bozuldu, elle düzeltilene kadar sürer
    private double _heatingLeft;    // arızadan önceki aşırı ısınma
    private double _temperature = Ambient;

    public string DeviceId => deviceId;
    public string Code => code;
    public string Name => name;
    public string State { get; private set; } = Idle;
    public string? FaultCode { get; private set; }
    public long Counter { get; private set; } = counter;
    public double Temperature => Math.Round(_temperature + (_random.NextDouble() - 0.5) * 0.6, 1);
    public double Current => Math.Round(State switch
    {
        Running => _workingCurrent * (1 + (_random.NextDouble() - 0.5) * 0.08) + (_heatingLeft > 0 ? 4 : 0),
        Idle => 1.2 + _random.NextDouble() * 0.2,
        _ => 0.3
    }, 1);

    /// <summary>Üzerindeki işin birim süresi; işi yoksa veya makine kayıtta durdurulmuşsa null.</summary>
    public double? UnitSeconds { get; set; }

    public void Break(string? faultCode = null, double seconds = double.PositiveInfinity)
    {
        _faultLeft = seconds;
        _heatingLeft = 0;
        FaultCode = faultCode ?? FaultCodes[_random.Next(FaultCodes.Length)];
        if (FaultCode == "ASIRI-ISINMA") _temperature = Math.Max(_temperature, 92);
        State = Fault;
    }

    public void Repair() => (_faultLeft, _pauseLeft, _heatingLeft, FaultCode) = (0, 0, 0, null);

    /// <returns>Durum değiştiyse true: cihaz sıradaki 10 saniyeyi beklemeden haber verir.</returns>
    public bool Advance(double seconds)
    {
        var before = State;
        if (_faultLeft > 0 && (_faultLeft -= seconds) <= 0) Repair();
        else if (_pauseLeft > 0) _pauseLeft -= seconds;

        State = _faultLeft > 0 ? Fault : UnitSeconds is null || _pauseLeft > 0 ? Idle : Running;
        if (State == Running)
        {
            _partProgress += seconds / UnitSeconds!.Value * (0.9 + _random.NextDouble() * 0.15);
            var parts = (long)_partProgress;
            Counter += parts;
            _partProgress -= parts;

            if (_heatingLeft > 0 && (_heatingLeft -= seconds) <= 0) Break("ASIRI-ISINMA", 300 + _random.NextDouble() * 900);
            else if (_random.NextDouble() < seconds / 1800) _pauseLeft = 20 + _random.NextDouble() * 100;     // saatte iki kısa duruş
            else if (_heatingLeft <= 0 && _random.NextDouble() < seconds / 36_000)                            // on saatte bir arıza
                if (_random.Next(2) == 0) _heatingLeft = 240;
                else Break(FaultCodes[_random.Next(1, FaultCodes.Length)], 300 + _random.NextDouble() * 900);
        }

        var target = State != Running ? Ambient : _heatingLeft > 0 ? 100 : _workingTemperature;
        _temperature += (target - _temperature) * (1 - Math.Exp(-seconds / (State == Running && _heatingLeft <= 0 ? 300 : 150)));
        return State != before;
    }
}
