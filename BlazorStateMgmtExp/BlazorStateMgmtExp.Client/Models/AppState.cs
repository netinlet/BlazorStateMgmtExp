using CSharpFunctionalExtensions;

namespace BlazorStateMgmtExp.Client.Models;

public enum ConnectivityState
{
    Online,
    Offline
}

public enum AvailabilityState
{
    Open,
    Closed
}

public record AppState(
    ConnectivityState Connectivity,
    AvailabilityState Availability,
    DateTime LastUpdated
)
{
    public bool CanAcceptInput => Connectivity == ConnectivityState.Online && Availability == AvailabilityState.Open;
    public bool IsFullyOperational => CanAcceptInput;
    
    public string StatusDescription => $"{Connectivity} & {Availability}";
    
    public AppState WithConnectivity(ConnectivityState connectivity) =>
        this with { Connectivity = connectivity, LastUpdated = DateTime.Now };
    
    public AppState WithAvailability(AvailabilityState availability) =>
        this with { Availability = availability, LastUpdated = DateTime.Now };
    
    public static AppState Default => new(
        ConnectivityState.Online,
        AvailabilityState.Open,
        DateTime.Now
    );
}