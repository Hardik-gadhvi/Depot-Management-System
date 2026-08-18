using Core.Common;
using Core.Entities;
using Application.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Infrastructure.Services
{
    public class JwtTokenService : IJwtTokenService
    {
        private const int RefreshTokenBytes = 64;

        private readonly JwtSettings _jwt;

        public JwtTokenService(IOptions<JwtSettings> jwt)
        {
            _jwt = jwt.Value;
        }

        public AccessToken GenerateAccessToken(User user, UserGrants grants)
        {
            var expiresAt = DateTime.UtcNow.AddMinutes(_jwt.AccessTokenExpiryMinutes);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email),
                // Unique per token, so an individual access token can be identified
                // in logs without logging the token itself.
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new("username", user.UserName)
            };

            foreach (var role in grants.Roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            // One claim per grant rather than a delimited list: a JWT is allowed
            // repeated claim types, and splitting a joined string is one more place
            // for a value to be mangled on the way back in.
            foreach (var divisionId in grants.DivisionIds)
            {
                claims.Add(new Claim(DmsClaims.Division, divisionId.ToString()));
            }

            foreach (var depotId in grants.DepotIds)
            {
                claims.Add(new Claim(DmsClaims.Depot, depotId.ToString()));
            }

            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)),
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials);

            return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
        }

        public RefreshTokenResult GenerateRefreshToken(Guid userId)
        {
            var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(RefreshTokenBytes));

            var entity = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TokenHash = HashRefreshToken(raw),
                ExpiryDate = DateTime.UtcNow.AddDays(_jwt.RefreshTokenExpiryDays),
                IsRevoked = false,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            return new RefreshTokenResult(entity, raw);
        }

        /// <summary>
        /// A plain SHA-256, deliberately not a slow KDF. The token is 64 bytes of
        /// cryptographic randomness, so there is no low-entropy secret to protect
        /// against brute force — and refresh happens often enough that a slow hash
        /// would be a self-inflicted bottleneck.
        /// </summary>
        public string HashRefreshToken(string rawToken)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
            return Convert.ToBase64String(hash);
        }
    }
}
