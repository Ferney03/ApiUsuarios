using LocalShare.Responses;
using LocalShared.Entities.Administracion;

namespace LocalBackend.Repositories.UnitsOfWork.Interfaces.Administracion
{
    public interface IUsuarioUnitOfWork
    {
        Task GetAllAsync();
        Task<ActionResponse<ClsMUsuario>> GetAsync(Guid Id);
        Task<ActionResponse<IEnumerable<ClsMUsuario>>> GetAsync();
        Task<ActionResponse<ClsMUsuario>> UpdateAsync(ClsMUsuario usuario);
        Task<ActionResponse<ClsMUsuario>> GetByEmailAsync(string email);
    }
}
