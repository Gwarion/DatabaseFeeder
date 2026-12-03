namespace DatabaseFeeder;

public interface IRunCoordinator
{
    RunSnapshot Start(RunRequest request);
    RunSnapshot? Find(Guid id);
    bool Cancel(Guid id);
}
