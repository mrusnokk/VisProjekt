namespace BikeShare.Domain.Observers;

public sealed record BikeDefectEvent(
    int KoloId,
    string KodKola,
    int ServisniUkolId,
    string TypZavady,
    string PopisZavady,
    string NahlasilEmail,
    DateTime Cas);

public interface IBikeDefectObserver
{
    void OnDefectReported(BikeDefectEvent defectEvent);
}
