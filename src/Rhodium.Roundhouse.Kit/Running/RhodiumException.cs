namespace Rhodium.Roundhouse.Running;

/// <summary>What kind of thing went wrong with Rhodium, for whoever does something about it.</summary>
public enum RhodiumFault
{
    /// <summary>Nothing answered, or what did isn't Rhodium.</summary>
    NoAnswer,

    /// <summary>Rhodium doesn't trust this computer, or isn't the one it paired with.</summary>
    Unpaired,

    /// <summary>Rhodium wouldn't do something. The connection goes on.</summary>
    Refused,

    /// <summary>The connection is over.</summary>
    Ended,

    /// <summary>It's on this side: the app can't be sent as it is, or the keys can't be read.</summary>
    Here,
}

/// <summary>Why an app couldn't be run on Rhodium, in words for whoever is making it.</summary>
public sealed class RhodiumException(RhodiumFault fault, string message, Exception? inner = null) : Exception(message, inner)
{
    public RhodiumFault Fault { get; } = fault;
}
