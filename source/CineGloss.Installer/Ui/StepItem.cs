using System.ComponentModel;
using CineGloss.Installer.Core;

namespace CineGloss.Installer.Ui;

public sealed class StepItem(InstallStep step, string title) : INotifyPropertyChanged
{
    private StepState state;

    public event PropertyChangedEventHandler? PropertyChanged;

    public InstallStep Step { get; } = step;
    public string Title { get; } = title;

    public StepState State
    {
        get => state;
        set
        {
            if (state == value)
                return;
            state = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(State)));
        }
    }
}
