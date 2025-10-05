using LocalShare.Responses;
using LocalShared.Entities.Administracion;
using LocalBackend.Data;
using Microsoft.EntityFrameworkCore;
using LocalBackend.Repositories.UnitsOfWork.Interfaces.Administracion;

namespace LocalBackend.Repositories.UnitsOfWork.implementation.Administracion
{
    public class UsuarioUnitOfWork : IUsuarioUnitOfWork
    {
        private readonly DataContext _context;

        public UsuarioUnitOfWork(DataContext context)
        {
            _context = context;
        }

        public async Task GetAllAsync()
        {
            await Task.CompletedTask;
        }

        public async Task<ActionResponse<ClsMUsuario>> GetAsync(Guid Id)
        {
            try
            {
                var usuario = await _context.Usuario
                    .FirstOrDefaultAsync(u => u.IdUsuario == Id);

                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = usuario != null,
                    Result = usuario,
                    Message = usuario == null ? "Usuario no encontrado" : null
                };
            }
            catch (Exception ex)
            {
                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = false,
                    Message = ex.Message
                };
            }
        }

        public async Task<ActionResponse<IEnumerable<ClsMUsuario>>> GetAsync()
        {
            try
            {
                var usuarios = await _context.Usuario
                    .Where(u => u.Estado == true)
                    .ToListAsync();

                return new ActionResponse<IEnumerable<ClsMUsuario>>
                {
                    WasSuccess = true,
                    Result = usuarios
                };
            }
            catch (Exception ex)
            {
                return new ActionResponse<IEnumerable<ClsMUsuario>>
                {
                    WasSuccess = false,
                    Message = ex.Message
                };
            }
        }

        public async Task<ActionResponse<ClsMUsuario>> UpdateAsync(ClsMUsuario usuario)
        {
            try
            {
                _context.Usuario.Update(usuario);
                await _context.SaveChangesAsync();

                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = true,
                    Result = usuario
                };
            }
            catch (Exception ex)
            {
                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = false,
                    Message = ex.Message
                };
            }
        }

        public async Task<ActionResponse<ClsMUsuario>> GetByEmailAsync(string email)
        {
            try
            {
                Console.WriteLine($"🔍 GetByEmailAsync - Buscando email: '{email}'");
                Console.WriteLine($"🔍 GetByEmailAsync - Email en minúsculas: '{email.ToLower()}'");

                // Primero contar todos los usuarios activos
                var totalUsuarios = await _context.Usuario.CountAsync(u => u.Estado == true);
                Console.WriteLine($"🔍 GetByEmailAsync - Total usuarios activos: {totalUsuarios}");

                // Buscar sin filtro de email para ver si hay usuarios
                var todosUsuarios = await _context.Usuario
                    .Where(u => u.Estado == true)
                    .Select(u => new { u.Correo, u.Nombre })
                    .ToListAsync();

                Console.WriteLine($"🔍 GetByEmailAsync - Usuarios encontrados:");
                foreach (var u in todosUsuarios)
                {
                    Console.WriteLine($"   - Email: '{u.Correo}' | Nombre: '{u.Nombre}'");
                }

                var usuario = await _context.Usuario
                    .FirstOrDefaultAsync(u => u.Correo.ToLower() == email.ToLower() && u.Estado == true);

                Console.WriteLine($"🔍 GetByEmailAsync - Usuario encontrado: {usuario != null}");
                if (usuario != null)
                {
                    Console.WriteLine($"✅ GetByEmailAsync - Usuario: {usuario.Nombre} ({usuario.Correo})");
                }
                else
                {
                    Console.WriteLine($"❌ GetByEmailAsync - No se encontró usuario con email: '{email}'");
                }

                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = usuario != null,
                    Result = usuario,
                    Message = usuario == null ? "Usuario no encontrado" : null
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ GetByEmailAsync - Error: {ex.Message}");
                Console.WriteLine($"❌ GetByEmailAsync - StackTrace: {ex.StackTrace}");
                return new ActionResponse<ClsMUsuario>
                {
                    WasSuccess = false,
                    Message = ex.Message
                };
            }
        }
    }
}
