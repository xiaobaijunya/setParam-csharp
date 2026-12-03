using System.ComponentModel;
using SetParam.Core.OpenUtau;
using SetParam.Core.Oto;

namespace SetParam.App;

/// <summary>八列参数表的一行；数值列可直接编辑并写回 <see cref="OtoEntry"/>。</summary>
public sealed class OtoRow : INotifyPropertyChanged
{
    private readonly bool _integerMilliseconds;

    public OtoRow(string setName, VoicebankOtoSet set, OtoEntry entry, bool integerMilliseconds)
    {
        SetName = setName;
        Set = set;
        Entry = entry;
        _integerMilliseconds = integerMilliseconds;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string SetName { get; }

    public VoicebankOtoSet Set { get; }

    public OtoEntry Entry { get; }

    public string FileName => Entry.FileName;

    public string S
    {
        get => Format(Entry.S);
        set => SetValue(value, v => Entry.S = v);
    }

    public string O
    {
        get => Format(Entry.O);
        set => SetValue(value, v => Entry.O = v);
    }

    public string P
    {
        get => Format(Entry.P);
        set => SetValue(value, v => Entry.P = v);
    }

    public string C
    {
        get => Format(Entry.C);
        set => SetValue(value, v => Entry.C = v);
    }

    public string E
    {
        get => Format(Entry.E);
        set => SetValue(value, v => Entry.E = v);
    }

    public string Alias
    {
        get => Entry.Alias;
        set
        {
            if (Entry.Alias == value)
            {
                return;
            }

            Entry.Alias = value;
            RaiseAll();
        }
    }

    public string Comment
    {
        get => Entry.Comment;
        set
        {
            if (Entry.Comment == value)
            {
                return;
            }

            Entry.Comment = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Comment)));
        }
    }

    public string WavPath => Path.Combine(Set.Directory, Entry.FileName);

    public void Refresh() => RaiseAll();

    private void SetValue(string? text, Action<OtoValue> apply)
    {
        if (!double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            RaiseAll();
            return;
        }

        if (_integerMilliseconds)
        {
            value = Math.Round(value, MidpointRounding.AwayFromZero);
        }

        apply(OtoValue.FromValue(value));
        RaiseAll();
    }

    private string Format(OtoValue value)
        => _integerMilliseconds
            ? Math.Round(value.Value, MidpointRounding.AwayFromZero).ToString("0")
            : value.Raw;

    private void RaiseAll()
    {
        foreach (var name in new[] { nameof(S), nameof(O), nameof(P), nameof(C), nameof(E), nameof(Alias), nameof(Comment) })
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
