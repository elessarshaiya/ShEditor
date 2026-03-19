using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ShEditor.Models;

public sealed class PropertyRow : INotifyPropertyChanged
{
    private string _value;
    private readonly Action<PropertyRow>? _changed;

    public PropertyRow(string name, string value, Action<PropertyRow>? changed = null)
    {
        Name = name;
        _value = value;
        _changed = changed;
    }

    public string Name { get; }

    public string Value
    {
        get => _value;
        set
        {
            if (_value == value)
                return;

            _value = value;
            OnPropertyChanged();
            _changed?.Invoke(this);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
