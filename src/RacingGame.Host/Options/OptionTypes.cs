namespace RacingGame.Host;

/// <summary>Le lecteur du launcher ne connaît que cette interface.</summary>
public interface IOptionCatalog
{
    IReadOnlyList<string> Groups { get; }
    string GroupLabel(string group);
    IReadOnlyList<OptionDescriptor> Descriptors { get; }
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    bool IsReadOnly { get; }
    long Revision { get; }
}
