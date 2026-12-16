using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface ILiveDisplayMemeRepository
{
    /// <summary>Every meme, newest first.</summary>
    Task<IList<LiveDisplayMeme>> GetAll();

    /// <summary>The meme, or null when there is none with this id.</summary>
    Task<LiveDisplayMeme?> GetById(Guid id);

    Task<int> Count();

    Task Create(LiveDisplayMeme meme);

    /// <summary>Removes the meme's row; the caller deletes its blob.</summary>
    Task Delete(Guid id);
}
