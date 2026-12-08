namespace SilentSignal
{
    public enum ChapterId
    {
        MainMenu = 0,
        Beach = 1,
        Camp = 2,
        Valley = 3,
        Forest = 4,
        Lab = 5,
        PowerStation = 6,
        CommBase = 7
    }

    public enum ItemId
    {
        None = 0,
        Flashlight,
        MapPiece1 = 3,
        MapPiece2,
        MapPiece3,
        ProtectiveGear,
        AccessCard,
        PowerReference,
        RadioComponent1,
        RadioComponent2,
        RadioComponent3,
        // Station Seven (Agent.md sections 4-7)
        MaintenanceCard = 20,
        CableLead,
        StormLantern
    }

    public enum ObjectiveId
    {
        None = 0,
        FindRouteInland,
        FindMapPiece,
        CrossValley,
        ReachLab,
        RecoverMapAndCard,
        RestorePower,
        ReachBase,
        SendDistress,
        ContactEstablished,
        FindIslandSurvey = 12,
        ReviewIslandSurvey,
        FindSurveyClues,
        ReachSpillway,
        TraverseTunnel = 17,
        TunnelExitReached,
        // Station Seven and the rescue (Agent.md sections 4-7)
        ClimbToStation,
        RestoreHubPower,
        RepairAntennaLink,
        TuneRescueWatch,
        CallRescue,
        SendLandingPoint,
        ReturnToCove,
        LightSignal,
        MeetRescue
    }
}
