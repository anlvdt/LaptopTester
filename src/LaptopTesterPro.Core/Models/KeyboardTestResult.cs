namespace LaptopTesterPro.Core.Models;

public enum KeyStatus
{
    NotTested,
    Working,
    Stuck,
    NotResponding
}

public record KeyTestResult(
    int VirtualKeyCode,
    string KeyName,
    KeyStatus Status,
    DateTime? TestedAt
);

public record KeyboardTestReport(
    List<KeyTestResult> Results,
    int TotalKeys,
    int TestedKeys,
    int WorkingKeys,
    int FailedKeys,
    DateTime StartTime,
    DateTime? EndTime,
    int MaxSimultaneousKeys = 0,       // N-key rollover: max keys pressed at once
    bool FnLockWarning = false,        // True when media keys detected instead of F-keys (Fn lock OFF)
    int KeyBounceCount = 0,            // Number of keys that exhibited confirmed chatter
    List<string>? ChatteredKeyNames = null  // Names of keys with confirmed chatter
);
