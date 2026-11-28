namespace CineGloss.Core.Input;

public enum InputKey { Space, A, D, S, T, M, L, Left, Right, Up, Down, F, Escape, O, R }

public readonly record struct KeyChord(InputKey Key, bool Control = false);
