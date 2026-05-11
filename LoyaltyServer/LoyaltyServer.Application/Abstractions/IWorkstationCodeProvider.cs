namespace LoyaltyServer.Application.Abstractions;

public interface IWorkstationCodeProvider
{
    string GetWorkstationCode();
    string GetMachineName();
}
