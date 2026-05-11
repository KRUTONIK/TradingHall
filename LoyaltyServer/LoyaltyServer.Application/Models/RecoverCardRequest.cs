namespace LoyaltyServer.Application.Models;

// Историческое имя файла сохранено для совместимости структуры проекта.
// В актуальной реализации вместо "восстановления карты" используется сценарий смены номера телефона через SMS-подтверждение.
public sealed record RecoverCardRequest(string OldPhone, string Name, string NewPhone);
