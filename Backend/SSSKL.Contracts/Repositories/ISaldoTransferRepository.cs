using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface ISaldoTransferRepository
{
    /// <summary>
    /// Takes the amount off the sender's saldo and adds it to the recipient's, and stores the transfer, in one
    /// transaction. The sender's update only matches while their saldo stays at or above zero, so two transfers at
    /// once can't both spend the same money. Throws <see cref="Domain.Exceptions.ConflictException"/> when the saldo
    /// isn't enough and <see cref="Domain.Exceptions.NotFoundException"/> when the recipient is gone or archived.
    /// With a <see cref="SaldoTransfer.RequestKey"/> that was used before nothing is booked and the earlier transfer
    /// is returned; otherwise the given one.
    /// </summary>
    Task<SaldoTransfer> Create(SaldoTransfer transfer);

    /// <summary>The transfer with this request key (with sender and recipient), or null.</summary>
    Task<SaldoTransfer?> GetByRequestKey(string requestKey);

    /// <summary>Transfers the user sent or received, newest first, with sender and recipient.</summary>
    Task<IList<SaldoTransfer>> GetPersonal(string userId, int skip, int take);
    Task<int> GetPersonalCount(string userId);
}
