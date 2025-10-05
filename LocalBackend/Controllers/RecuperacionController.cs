using LocalBackend.Repositories.UnitsOfWork.Interfaces.Administracion;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mail;
using System.Net;
using System.Collections.Concurrent;

namespace LocalBackend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RecuperacionController : ControllerBase
    {
        private readonly IUsuarioUnitOfWork _usuarioUnitOfWork;
        private readonly IConfiguration _configuration;

        // Almacenamiento temporal de códigos en memoria
        private static readonly ConcurrentDictionary<string, CodigoTemporal> _codigos = new();

        public RecuperacionController(IUsuarioUnitOfWork usuarioUnitOfWork, IConfiguration configuration)
        {
            _usuarioUnitOfWork = usuarioUnitOfWork;
            _configuration = configuration;
        }

        [HttpPost("solicitar")]
        public async Task<IActionResult> SolicitarRecuperacion([FromBody] SolicitudRequest request)
        {
            try
            {
                Console.WriteLine($"📥 Request recibido - Raw request object: {request}");
                Console.WriteLine($"📥 Request.Correo value: '{request?.Correo ?? "NULL"}'");
                Console.WriteLine($"📥 Request.Correo length: {request?.Correo?.Length ?? 0}");
                Console.WriteLine($"📥 Request.Correo is null or empty: {string.IsNullOrEmpty(request?.Correo)}");

                if (request == null)
                {
                    Console.WriteLine($"❌ Request object is NULL");
                    return BadRequest(new { success = false, message = "Request inválido" });
                }

                if (string.IsNullOrEmpty(request.Correo))
                {
                    Console.WriteLine($"❌ Correo está vacío o nulo");
                    return BadRequest(new { success = false, message = "El correo es requerido" });
                }

                Console.WriteLine($"🔍 Buscando usuario: {request.Correo}");

                var usuarioResponse = await _usuarioUnitOfWork.GetByEmailAsync(request.Correo);
                if (!usuarioResponse.WasSuccess || usuarioResponse.Result == null)
                {
                    Console.WriteLine($"❌ Usuario no encontrado: {request.Correo}");
                    return BadRequest(new { success = false, message = "No existe un usuario activo con ese correo" });
                }

                var usuario = usuarioResponse.Result;
                Console.WriteLine($"✅ Usuario encontrado: {usuario.Nombre}");

                // Generar código de 6 dígitos
                var codigo = new Random().Next(100000, 999999).ToString();

                // Guardar código temporalmente (15 minutos)
                _codigos[request.Correo] = new CodigoTemporal
                {
                    Codigo = codigo,
                    UsuarioId = usuario.IdUsuario,
                    Expiracion = DateTime.Now.AddMinutes(15),
                    Intentos = 0
                };

                // Enviar correo
                var enviado = await EnviarCorreo(request.Correo, usuario.Nombre, codigo);

                if (enviado)
                {
                    Console.WriteLine($"📧 Correo enviado a: {request.Correo}");
                    return Ok(new
                    {
                        success = true,
                        message = "Código enviado a tu correo electrónico",
                        // SOLO PARA DESARROLLO - QUITAR EN PRODUCCIÓN
                        codigoTemporal = codigo
                    });
                }
                else
                {
                    Console.WriteLine($"❌ Error enviando correo a: {request.Correo}");
                    return Ok(new
                    {
                        success = true,
                        message = "Código generado (correo simulado)",
                        codigoTemporal = codigo // Para desarrollo
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error: {ex.Message}");
                return StatusCode(500, new { success = false, message = "Error interno", error = ex.Message });
            }
        }

        [HttpPost("verificar")]
        public async Task<IActionResult> VerificarCodigo([FromBody] VerificarRequest request)
        {
            try
            {
                Console.WriteLine($"🔐 Verificando código para: {request.Correo}");

                if (!_codigos.TryGetValue(request.Correo, out var codigoInfo))
                {
                    return BadRequest(new { success = false, message = "No hay solicitud activa para este correo" });
                }

                if (DateTime.Now > codigoInfo.Expiracion)
                {
                    _codigos.TryRemove(request.Correo, out _);
                    return BadRequest(new { success = false, message = "El código ha expirado" });
                }

                if (codigoInfo.Intentos >= 3)
                {
                    _codigos.TryRemove(request.Correo, out _);
                    return BadRequest(new { success = false, message = "Demasiados intentos fallidos" });
                }

                if (codigoInfo.Codigo != request.Codigo)
                {
                    codigoInfo.Intentos++;
                    return BadRequest(new { success = false, message = $"Código incorrecto. Intentos restantes: {3 - codigoInfo.Intentos}" });
                }

                // Código correcto - generar token
                var token = Guid.NewGuid().ToString();
                codigoInfo.Token = token;

                Console.WriteLine($"✅ Código verificado para: {request.Correo}");
                return Ok(new
                {
                    success = true,
                    message = "Código verificado correctamente",
                    token,
                    usuarioId = codigoInfo.UsuarioId
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error verificando: {ex.Message}");
                return StatusCode(500, new { success = false, message = "Error interno", error = ex.Message });
            }
        }

        [HttpPost("cambiar-contrasena")]
        public async Task<IActionResult> CambiarContrasena([FromBody] CambiarRequest request)
        {
            try
            {
                Console.WriteLine($"🔄 Cambiando contraseña con token: {request.Token}");

                // Buscar token válido
                var entrada = _codigos.FirstOrDefault(x => x.Value.Token == request.Token);
                if (entrada.Key == null)
                {
                    return BadRequest(new { success = false, message = "Token inválido" });
                }

                var codigoInfo = entrada.Value;
                if (DateTime.Now > codigoInfo.Expiracion)
                {
                    _codigos.TryRemove(entrada.Key, out _);
                    return BadRequest(new { success = false, message = "Token expirado" });
                }

                // Obtener usuario usando tu UnitOfWork
                var usuarioResponse = await _usuarioUnitOfWork.GetAsync(codigoInfo.UsuarioId);
                if (!usuarioResponse.WasSuccess || usuarioResponse.Result == null)
                {
                    return BadRequest(new { success = false, message = "Usuario no encontrado" });
                }

                var usuario = usuarioResponse.Result;

                // Hashear nueva contraseña (mismo método que usas)
                usuario.Contrasena = HashearContrasena(request.NuevaContrasena);
                usuario.NumIntentos = 0; // Resetear intentos

                // Actualizar usando tu UnitOfWork
                var updateResponse = await _usuarioUnitOfWork.UpdateAsync(usuario);
                if (!updateResponse.WasSuccess)
                {
                    return BadRequest(new { success = false, message = "Error al actualizar contraseña" });
                }

                // Limpiar código usado
                _codigos.TryRemove(entrada.Key, out _);

                Console.WriteLine($"✅ Contraseña cambiada para: {usuario.Correo}");
                return Ok(new { success = true, message = "Contraseña actualizada exitosamente" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error cambiando contraseña: {ex.Message}");
                return StatusCode(500, new { success = false, message = "Error interno", error = ex.Message });
            }
        }

        private async Task<bool> EnviarCorreo(string correo, string nombre, string codigo)
        {
            try
            {
                var smtpHost = _configuration["Email:SmtpHost"] ?? "smtp.gmail.com";
                var smtpPort = int.Parse(_configuration["Email:SmtpPort"] ?? "587");
                var smtpUser = _configuration["Email:SmtpUser"] ?? "";
                var smtpPass = _configuration["Email:SmtpPassword"] ?? "";

                Console.WriteLine($"📧 Configuración SMTP: Host={smtpHost}, Port={smtpPort}, User={smtpUser}");

                if (string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
                {
                    Console.WriteLine($"⚠️ Configuración de email vacía. Código: {codigo}");
                    return false; // Simular fallo para mostrar código en respuesta
                }

                using var client = new SmtpClient(smtpHost, smtpPort)
                {
                    EnableSsl = true,
                    UseDefaultCredentials = false, // IMPORTANTE: debe ser false antes de asignar credenciales
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    Timeout = 60000 // 60 segundos timeout
                };

                // Asignar credenciales DESPUÉS de UseDefaultCredentials = false
                client.Credentials = new NetworkCredential(smtpUser, smtpPass);

                Console.WriteLine($"📧 Cliente SMTP configurado correctamente");

                var mensaje = new MailMessage
                {
                    From = new MailAddress(smtpUser, "Sistema Acuapónico"),
                    Subject = "🔐 Código de Recuperación",
                    Body = $@"
                        <h2>Hola {nombre},</h2>
                        <p>Tu código de recuperación es:</p>
                        <h1 style='color: #4CAF50; font-size: 48px; text-align: center;'>{codigo}</h1>
                        <p>Este código expira en 15 minutos.</p>
                        <p>Si no solicitaste este cambio, ignora este correo.</p>
                    ",
                    IsBodyHtml = true
                };

                mensaje.To.Add(correo);

                Console.WriteLine($"📧 Enviando correo a: {correo}");
                await client.SendMailAsync(mensaje);
                Console.WriteLine($"✅ Correo enviado exitosamente");

                return true;
            }
            catch (SmtpException smtpEx)
            {
                Console.WriteLine($"❌ Error SMTP específico: {smtpEx.Message}");
                Console.WriteLine($"❌ StatusCode: {smtpEx.StatusCode}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error general enviando correo: {ex.Message}");
                Console.WriteLine($"❌ StackTrace: {ex.StackTrace}");
                return false;
            }
        }

        private string HashearContrasena(string contrasena)
        {
            using var sha512 = System.Security.Cryptography.SHA512.Create();
            var hashBytes = sha512.ComputeHash(System.Text.Encoding.UTF8.GetBytes(contrasena));
            return Convert.ToHexString(hashBytes);
        }
    }

    // Clases para requests
    public class SolicitudRequest
    {
        public string Correo { get; set; } = string.Empty;
    }

    public class VerificarRequest
    {
        public string Correo { get; set; } = string.Empty;
        public string Codigo { get; set; } = string.Empty;
    }

    public class CambiarRequest
    {
        public string Token { get; set; } = string.Empty;
        public string NuevaContrasena { get; set; } = string.Empty;
    }

    // Clase para almacenar códigos temporalmente
    public class CodigoTemporal
    {
        public string Codigo { get; set; } = string.Empty;
        public Guid UsuarioId { get; set; }
        public DateTime Expiracion { get; set; }
        public int Intentos { get; set; }
        public string? Token { get; set; }
    }
}
