namespace MediaStation.App.Hosts.Native;

/// <summary>The answer of <c>ActivateApplication</c> for a program of the Store: its HRESULT and, on success, the id of the process.</summary>
internal readonly record struct StoreActivation(int HResult, int ProcessId);
