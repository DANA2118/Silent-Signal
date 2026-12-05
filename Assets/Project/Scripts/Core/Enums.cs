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
        RadioComponent3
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
        RestoreStationRelay = 17,
        TuneStationRadio,
        ReturnToRescueCove,
        BoardRescueBoat
    }
}
