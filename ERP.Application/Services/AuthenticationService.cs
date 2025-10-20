using ERP.Application.Common.Interfaces;
using ERP.Application.Common.Security;
using ERP.Application.DTOs.Authentication;
using ERP.Domain.Entities;
using ERP.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Application.Services
{
    public class AuthenticationService : IAuthenticationService
    {
        private readonly IUserRepository _userRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IConfiguration _configuration;
        private readonly IPasswordHasher _passwordHasher;

        public AuthenticationService(
            IUserRepository userRepository,
            IRefreshTokenRepository refreshTokenRepository,
            IConfiguration configuration,
            IPasswordHasher passwordHasher)
        {
            _userRepository = userRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _configuration = configuration;
            _passwordHasher = passwordHasher;
        }

        public async Task<RegisterResponse> RegisterAsync(RegisterRequest request)
        {
            // Validate password policy
            var passwordValidation = PasswordValidator.Validate(request.Password);
            if (!passwordValidation.IsValid)
            {
                throw new ArgumentException($"Password validation failed: {string.Join(", ", passwordValidation.Errors)}");
            }

            // Check if email already exists
            if (await _userRepository.EmailExistsAsync(request.Email))
            {
                throw new ArgumentException("Email already exists.");
            }

            // Validate roles
            var validRoles = await ValidateRolesAsync(request.Roles);
            if (validRoles.Count == 0)
            {
                throw new ArgumentException("No valid roles provided. Valid roles are: Viewer, Editor");
            }

            // Create user
            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = request.Email,
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                CreatedAt = DateTime.UtcNow
            };

            await _userRepository.AddAsync(user);

            // Assign roles to user
            await AssignRolesToUserAsync(user.Id, validRoles);

            return new RegisterResponse
            {
                UserId = user.Id,
                Email = user.Email,
                Roles = validRoles,
                Message = "User registered successfully"
            };
        }

        private async Task<List<string>> ValidateRolesAsync(List<string> requestedRoles)
        {
            var validRoles = new List<string>();
            var allRoles = await _userRepository.GetAllRolesAsync();

            foreach (var role in requestedRoles)
            {
                if (allRoles.Any(r => r.Name == role))
                {
                    validRoles.Add(role);
                }
            }

            // If no roles specified, default to Viewer
            if (validRoles.Count == 0 && requestedRoles.Count == 0)
            {
                validRoles.Add("Viewer");
            }

            return validRoles;
        }

        private async Task AssignRolesToUserAsync(Guid userId, List<string> roles)
        {
            var allRoles = await _userRepository.GetAllRolesAsync();

            foreach (var roleName in roles)
            {
                var role = allRoles.FirstOrDefault(r => r.Name == roleName);
                if (role != null)
                {
                    var userRole = new UserRole
                    {
                        UserId = userId,
                        RoleId = role.Id
                    };
                    await _userRepository.AddUserRoleAsync(userRole);
                }
            }
        }
        public async Task<LoginResponse> LoginAsync(LoginRequest request, string ipAddress)
        {
            var user = await _userRepository.GetByEmailAsync(request.Email);

            // Check if user exists and account is locked
            if (user == null || user.IsLockedOut)
            {
                throw new UnauthorizedAccessException("Invalid login attempt.");
            }

            // Verify password
            if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                user.FailedLoginAttempts++;

                // Lock account after 5 failed attempts
                if (user.FailedLoginAttempts >= 5)
                {
                    user.LockoutEnd = DateTime.UtcNow.AddMinutes(30); // Lock for 30 minutes
                }

                await _userRepository.UpdateAsync(user);
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            // Reset failed attempts on successful login
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
            await _userRepository.UpdateAsync(user);

            // Generate tokens
            var token = GenerateJwtToken(user);
            var refreshToken = GenerateRefreshToken(ipAddress);

            // Save refresh token
            refreshToken.UserId = user.Id;
            await _refreshTokenRepository.AddAsync(refreshToken);

            // Get user roles
            var roles = await _userRepository.GetUserRolesAsync(user.Id);

            return new LoginResponse
            {
                Token = token,
                RefreshToken = refreshToken.Token,
                UserId = user.Id,
                Email = user.Email,
                Roles = roles,
                TokenExpiry = DateTime.UtcNow.AddHours(GetJwtExpiryHours())
            };
        }

        private string GenerateJwtToken(User user)
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.ASCII.GetBytes(_configuration["Jwt:Secret"]!);

            // Get user roles
            var roles = _userRepository.GetUserRolesAsync(user.Id).Result;
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email)
            };

            // Add role claims
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddHours(GetJwtExpiryHours()),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(key),
                    SecurityAlgorithms.HmacSha256Signature
                ),
                Issuer = _configuration["Jwt:Issuer"],
                Audience = _configuration["Jwt:Audience"]
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        private RefreshToken GenerateRefreshToken(string ipAddress)
        {
            return new RefreshToken
            {
                Token = GenerateRandomToken(),
                Expires = DateTime.UtcNow.AddDays(GetRefreshTokenExpiryDays()),
                Created = DateTime.UtcNow,
                CreatedByIp = ipAddress
            };
        }

        private string GenerateRandomToken()
        {
            var randomBytes = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);
            return Convert.ToBase64String(randomBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", "");
        }

        public async Task<LoginResponse> RefreshTokenAsync(string refreshToken, string ipAddress)
        {
            var user = await GetUserFromRefreshToken(refreshToken);
            var existingToken = await _refreshTokenRepository.GetByTokenAsync(refreshToken);

            if (existingToken == null || !existingToken.IsActive)
                throw new UnauthorizedAccessException("Invalid refresh token");

            // Rotate refresh token
            var newRefreshToken = GenerateRefreshToken(ipAddress);

            // Revoke old token
            existingToken.Revoked = DateTime.UtcNow;
            existingToken.RevokedByIp = ipAddress;
            existingToken.ReplacedByToken = newRefreshToken.Token;

            await _refreshTokenRepository.UpdateAsync(existingToken);

            // Save new token
            newRefreshToken.UserId = user.Id;
            await _refreshTokenRepository.AddAsync(newRefreshToken);

            // Generate new JWT
            var jwtToken = GenerateJwtToken(user);
            var roles = await _userRepository.GetUserRolesAsync(user.Id);

            return new LoginResponse
            {
                Token = jwtToken,
                RefreshToken = newRefreshToken.Token,
                UserId = user.Id,
                Email = user.Email,
                Roles = roles,
                TokenExpiry = DateTime.UtcNow.AddHours(GetJwtExpiryHours())
            };
        }

        public async Task<bool> RevokeTokenAsync(string refreshToken, string ipAddress)
        {
            var token = await _refreshTokenRepository.GetByTokenAsync(refreshToken);
            if (token == null || !token.IsActive)
                return false;

            token.Revoked = DateTime.UtcNow;
            token.RevokedByIp = ipAddress;
            await _refreshTokenRepository.UpdateAsync(token);

            return true;
        }

        public async Task<bool> IsPasswordValidAsync(string email, string password)
        {
            var user = await _userRepository.GetByEmailAsync(email);
            return user != null && _passwordHasher.VerifyPassword(password, user.PasswordHash);
        }

        private async Task<User> GetUserFromRefreshToken(string refreshToken)
        {
            var user = await _userRepository.GetByRefreshTokenAsync(refreshToken);
            if (user == null)
                throw new UnauthorizedAccessException("Invalid refresh token");
            return user;
        }

        private int GetJwtExpiryHours() => _configuration.GetValue<int>("Jwt:ExpiryHours", 1);
        private int GetRefreshTokenExpiryDays() => _configuration.GetValue<int>("Jwt:RefreshTokenExpiryDays", 7);
    }
}
