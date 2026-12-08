
using Microsoft.Extensions.Hosting;

namespace Mma.Services.Account
{
    public class AccountService : IDisposable
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private ILogger<AccountService> _logger;
        private readonly JwtConfig _jwtConfig;
        private readonly TokenValidationParameters _tokenValidationParameters;
        private readonly PasswordHasher _passwordHasher;
        private readonly IHostEnvironment _env;

        public AccountService(IServiceScopeFactory scopeFactory, ILogger<AccountService> logger, IOptionsMonitor<JwtConfig> optionsMonitor, TokenValidationParameters tokenValidationParameters, PasswordHasher passwordHasher, IHostEnvironment env)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _jwtConfig = optionsMonitor.CurrentValue;
            _tokenValidationParameters = tokenValidationParameters;
            _passwordHasher = passwordHasher;
            _env = env;
        }

        public async Task<ResultViewModel<RegistrationResponse>> Register(RegisterDto model)
        {
            if (model.Password != model.ConfirmPassword)
            {
                return ResultViewModel<RegistrationResponse>.Error(messages: new() { ResourcesKeys.PASSWORDS_MISMATCH });

            }

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var userExists = await userManager.FindByNameAsync(model.Username).ConfigureAwait(false);
            if (userExists != null)
            {
                return ResultViewModel<RegistrationResponse>.Error(messages: new() { ResourcesKeys.USER_ALREADY_EXISTS });
            }


            await using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();

            AppUser user = new(new()
            {
                Email = model.Email,
                NormalizedEmail = model.Email.ToUpper(),
                UserName = model.Username,
                NormalizedUserName = model.Username.ToUpper(),
                FullName = model.FullName,
                PhoneNumber = model.PhoneNumber,
                SecurityStamp = Guid.NewGuid().ToString(),
                EmailConfirmed = false,
                PhoneNumberConfirmed = false,
                PasswordHash = _passwordHasher.Hash(model.Password),
            });



            var result = await userManager.CreateAsync(user).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                return ResultViewModel<RegistrationResponse>.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            // Security: Never allow self-registration to assign arbitrary roles (prevents privilege escalation)
            using var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
            const string defaultRole = "User";
            if (!await roleManager.RoleExistsAsync(defaultRole).ConfigureAwait(false))
                await roleManager.CreateAsync(new AppRole(defaultRole)).ConfigureAwait(false);

            await userManager.AddToRoleAsync(user, defaultRole).ConfigureAwait(false);

            var jwtToken = await GenerateJwtToken(user);

            // send confirmation email 
            string confirmationToken = await userManager.
                 GenerateEmailConfirmationTokenAsync(user);


            string pin = confirmationToken.ExtractPin();
            user.AddUserToken(new AppUserTokenModifyModel
            {
                UserId = user.Id,
                Value = pin,
                Token = confirmationToken,
                LoginProvider = TokenTypes.EMAIL_CONFIRMATION,
                Name = TokenTypes.EMAIL_CONFIRMATION
            });

            _ = await context.SaveChangesAsync();

            //send email
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
            _ = emailService.Send(user.Email, TokenTypes.EMAIL_CONFIRMATION, $"Your pin code is: {pin}");

            return ResultViewModel<RegistrationResponse>.Success(new()
            {
                RefreshToken = jwtToken.RefreshToken,
                Token = jwtToken.Token
            }, messages: new() { ResourcesKeys.USER_CREATED_SUCCESS });

        }


        public async Task<ResultViewModel<TokenDto>> Login(LoginDto model)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>();

            var user = await userManager.FindByNameAsync(model.Username).ConfigureAwait(false);
            if (user == null)
            {
                return ResultViewModel<TokenDto>.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            if (await userManager.IsLockedOutAsync(user).ConfigureAwait(false))
            {
                return ResultViewModel<TokenDto>.Error(messages: new() { "Account is temporarily locked due to multiple failed login attempts." });
            }

            var result = _passwordHasher.Verify(model.Password, user.PasswordHash);
            if (!result)
            {
                await userManager.AccessFailedAsync(user).ConfigureAwait(false);
                return ResultViewModel<TokenDto>.Error(messages: new() { ResourcesKeys.PASSWORD_INVALID });
            }

            await userManager.ResetAccessFailedCountAsync(user).ConfigureAwait(false);

            if (user.TwoFactorEnabled)
            {
                return ResultViewModel<TokenDto>.Success(new() { RequiresTwoFactor = true }, messages: new() { "Two-factor authentication required" });
            }

            var jwtToken = await GenerateJwtToken(user);
            return ResultViewModel<TokenDto>.Success(new() { RefreshToken = jwtToken.RefreshToken, Token = jwtToken.Token }, messages: new()
            { "User logged in successfully" });
        }

        public async Task<AcknowledgeViewModel> Logout(Guid userId)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>();

            var user = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.USER_NOT_EXIST]);
            }

            using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
            var userTokens = await context.UserTokens
                .Where(t => t.UserId == userId && t.Name == TokenTypes.LOGIN_TOKEN)
                .ToListAsync()
                .ConfigureAwait(false);

            if (userTokens.Count > 0)
            {
                var cacheService = scope.ServiceProvider.GetService<ICacheService>();
                foreach (var userToken in userTokens)
                {
                    if (!string.IsNullOrEmpty(userToken.Token))
                    {
                        cacheService?.Remove($"TokenAlive:{userToken.Token}");
                    }
                    if (!string.IsNullOrEmpty(userToken.Value))
                    {
                        var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(userToken.Value)));
                        cacheService?.Remove($"TokenAlive:{sha}");
                    }
                }

                context.UserTokens.RemoveRange(userTokens);
                _ = await context.SaveChangesAsync().ConfigureAwait(false);
            }

            return AcknowledgeViewModel.Success(messages: new() { "User logged out" });

        }

        public async Task<ResultViewModel<TokenDto>> ResetPassword(ResetPasswordDto model)
        {
            if (model.NewPassword != model.ConfirmPassword)
            {
                return ResultViewModel<TokenDto>.Error(
                messages: new() { ResourcesKeys.PASSWORDS_MISMATCH });
            }

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(model.Username).ConfigureAwait(false);
            if (user == null)
            {
                return ResultViewModel<TokenDto>.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }



            var result = await userManager.ResetPasswordAsync(user, model.Token, model.NewPassword).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return ResultViewModel<TokenDto>.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            user.ResetPassword(_passwordHasher.Hash(model.NewPassword));
            var updates = await userManager.UpdateAsync(user).ConfigureAwait(false);

            if (!updates.Succeeded)
            {
                return ResultViewModel<TokenDto>.Error(messages: updates.Errors.Select(e => e.Description).ToList());
            }

            var jwtToken = await GenerateJwtToken(user);
            return ResultViewModel<TokenDto>.Success(new() { RefreshToken = jwtToken.RefreshToken, Token = jwtToken.Token },
                messages: new() { ResourcesKeys.PASSWORD_RESET_SUCCESS });
        }

        public async Task<AcknowledgeViewModel> EnableTwoFactorAuthentication(EnableTwoFactorAuthenticationDto model)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(model.UserName).ConfigureAwait(false);
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            var result = await userManager.SetTwoFactorEnabledAsync(user, model.Enabled).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            return AcknowledgeViewModel.Success(messages: new() { ResourcesKeys.TWO_FACTOR_ENABLED_SUCCESS });
        }

        public async Task<ResultViewModel<string>> GenerateOtp(string userName, string phoneNumber = null)
        {
            if (string.IsNullOrEmpty(userName))
            {
                return new ResultViewModel<string>
                {
                    IsSuccess = false,
                    Messages = { ResourcesKeys.USER_NOT_EXIST }
                };
            }

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
            if (user == null)
            {
                return new ResultViewModel<string>
                {
                    IsSuccess = false,
                    Messages = { ResourcesKeys.USER_NOT_EXIST }
                };
            }

            if (_env.IsDevelopment())
            {
                return new ResultViewModel<string>
                {
                    IsSuccess = true,
                    Data = "123456"
                };
            }

            var targetPhoneNumber = phoneNumber ?? user.PhoneNumber;
            var otp = await userManager.GenerateChangePhoneNumberTokenAsync(user, targetPhoneNumber).ConfigureAwait(false);
            return new ResultViewModel<string>
            {
                IsSuccess = true,
                Data = otp
            };
        }
        public async Task<ResultViewModel<TokenDto>> ValidateOtp(string userName, string otp)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
            if (user == null)
            {
                return ResultViewModel<TokenDto>.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            if (_env.IsDevelopment() && otp == "123456")
            {
                var jwtToken = await GenerateJwtToken(user);
                return ResultViewModel<TokenDto>.Success(new() { RefreshToken = jwtToken.RefreshToken, Token = jwtToken.Token },
                    messages: new() { ResourcesKeys.OTP_VALIDATION_SUCCESS });
            }

            var result = await userManager.VerifyTwoFactorTokenAsync(user, "Phone", otp.ToString()).ConfigureAwait(false);
            if (!result)
            {
                return ResultViewModel<TokenDto>.Error(messages: new() { ResourcesKeys.OTP_INVALID });
            }

            var prodJwtToken = await GenerateJwtToken(user);
            return ResultViewModel<TokenDto>.Success(new() { RefreshToken = prodJwtToken.RefreshToken, Token = prodJwtToken.Token }, 
                messages: new() { ResourcesKeys.OTP_VALIDATION_SUCCESS });
        }

        public async Task<ResultViewModel<TokenDto>> VerifyToken(TokenDto tokenRequest)
        {
            var jwtTokenHandler = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler();
            try
            {
                var validationParams = _tokenValidationParameters.Clone();
                validationParams.ValidateLifetime = false;

                var validationResult = await jwtTokenHandler.ValidateTokenAsync(tokenRequest.Token, validationParams);
                if (!validationResult.IsValid || validationResult.SecurityToken is not Microsoft.IdentityModel.JsonWebTokens.JsonWebToken jsonWebToken)
                {
                    return new()
                    {
                        IsSuccess = false,
                        Messages = { ResourcesKeys.TOKEN_INVALID }
                    };
                }

                // Verify the inner JWS (for JWE) or JWS algorithm is HS256
                var signingAlg = jsonWebToken.InnerToken?.Alg ?? jsonWebToken.Alg;
                if (!string.Equals(signingAlg, SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
                {
                    return new()
                    {
                        IsSuccess = false,
                        Messages = { ResourcesKeys.TOKEN_INVALID }
                    };
                }

                var expClaim = validationResult.ClaimsIdentity?.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;
                if (!long.TryParse(expClaim, out var utcExpiryDate))
                {
                    return new()
                    {
                        IsSuccess = false,
                        Messages = { ResourcesKeys.TOKEN_INVALID }
                    };
                }

                var expDate = UnixTimeStampToDateTime(utcExpiryDate);

                if (expDate > DateTime.UtcNow)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.TOKEN_NOT_EXPIRED_CANNOT_REFRESH },
                        IsSuccess = false
                    };
                }

                // Check the token we got if its saved in the db
                using var scope = _scopeFactory.CreateScope();
                using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
                var storedRefreshToken = await context.AppRefreshTokens.FirstOrDefaultAsync(x => x.Token == tokenRequest.RefreshToken);

                if (storedRefreshToken == null)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.REFRESH_TOKEN_NOT_EXIST },
                        IsSuccess = false
                    };
                }

                // Check the date of the saved token if it has expired
                if (DateTime.UtcNow > storedRefreshToken.ExpiryDate)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.TOKEN_EXPIRED },
                        IsSuccess = false
                    };
                }

                // check if the refresh token has been used
                if (storedRefreshToken.IsUsed)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.TOKEN_USED },
                        IsSuccess = false
                    };
                }

                // Check if the token is revoked
                if (storedRefreshToken.IsRevoked)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.TOKEN_REVOKED },
                        IsSuccess = false
                    };
                }

                // we are getting here the jwt token id
                var jti = validationResult.ClaimsIdentity?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

                // check the id that the received token has against the id saved in the db
                if (string.IsNullOrEmpty(jti) || storedRefreshToken.JwtId != jti)
                {
                    return new()
                    {
                        Messages = { ResourcesKeys.TOKEN_INVALID },
                        IsSuccess = false
                    };
                }

                storedRefreshToken.MarkAsUsed();
                context.AppRefreshTokens.Update(storedRefreshToken);
                await context.SaveChangesAsync();
                using var _userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                var dbUser = await _userManager.FindByIdAsync(storedRefreshToken.UserId.ToString());
                var genratedToken = await GenerateJwtToken(dbUser);

                return new()
                {
                    IsSuccess = true,
                    Data = new()
                    {
                        Token = genratedToken.Token,
                        RefreshToken = genratedToken.RefreshToken,
                    }
                };

            }
            catch (Exception ex)
            {
                _logger.LogError($"{DateTime.UtcNow} - {nameof(VerifyToken)}", tokenRequest, ex);
                return new()
                {
                    Messages = { ResourcesKeys.TOKEN_VALIDATION_FAILED },
                    IsSuccess = false
                };
            }
        }

        private async Task<TokenDto> GenerateJwtToken(AppUser user)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

            var userRoles = await userManager.GetRolesAsync(user).ConfigureAwait(false);



            var token = JweTokenGenerator.GenerateJweToken(_tokenValidationParameters, user, userRoles, out var jti);

            var refreshToken = new AppRefreshToken(new()
            {

                JwtId = jti,
                IsUsed = false,
                UserId = user.Id,
                CreatedDate = DateTime.UtcNow,
                ExpiryDate = DateTime.UtcNow.AddYears(1),
                IsRevoked = false,
                Token = RandomString(25) + Guid.NewGuid()

            });

            using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
            await context.AppRefreshTokens.AddAsync(refreshToken);

            await RemoveLoginTokens(user.Id, context.Database.GetDbConnection());

            await context.UserTokens.AddAsync(new(new()
            {
                UserId = user.Id,
                LoginProvider = TokenTypes.LOGIN_TOKEN,
                Token = token.ToUniqueNumericValue().ToString(),
                Value = token,
                Name = TokenTypes.LOGIN_TOKEN
            }));

            _ = await context.SaveChangesAsync();

            return new()
            {
                Token = token,
                RefreshToken = refreshToken.Token
            };
        }

        private static async Task RemoveLoginTokens(Guid userId, DbConnection connection)
        {

            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();

            _ = await connection.ExecuteAsync("Delete from AppUserTokens where UserId=@UserId and Name=@Provider", new { UserId = userId, Provider = TokenTypes.LOGIN_TOKEN });
        }

        private DateTime UnixTimeStampToDateTime(double unixTimeStamp)
        {
            // Unix timestamp is seconds past epoch
            DateTime dtDateTime = new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc);
            dtDateTime = dtDateTime.AddSeconds(unixTimeStamp).ToUniversalTime();
            return dtDateTime;
        }
        public string RandomString(int length)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            return System.Security.Cryptography.RandomNumberGenerator.GetString(chars, length);
        }

        public async Task<AcknowledgeViewModel> ConfirmEmail(Guid userId, string pin)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();

            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.USER_NOT_EXIST]);
            }

            var userToken = await context.UserTokens.FirstOrDefaultAsync(e => e.UserId == userId && e.LoginProvider == TokenTypes.EMAIL_CONFIRMATION && e.Value == pin);
            if (userToken == null)
            {
                _logger.LogInformation($"{DateTime.UtcNow} - Info on {nameof(ConfirmEmail)}: Token does not exist", userId, pin);
                return new()
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Messages = { ResourcesKeys.TOKEN_NOT_EXIST }
                };
            }

            user.UserTokens.Remove(userToken);
            IdentityResult result = await userManager.
                ConfirmEmailAsync(user, userToken.Token);

            if (!result.Succeeded)
            {
                _logger.LogInformation($"{DateTime.UtcNow} - Info on {nameof(ConfirmEmail)}: Error while confirming your email", userId, pin, userToken);
                return new()
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Messages = { ResourcesKeys.EMAIL_CONFIRM_ERROR }
                };
            }

            _ = await context.SaveChangesAsync();

            return new()
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.EMAIL_CONFIRM_SUCCESS }
            };
        }

        public async Task<AcknowledgeViewModel> ForgetPassword(ForgotPasswordDto model)
        {

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(model.Email).ConfigureAwait(false);

            if (user == null)
            {
                return new()
                {
                    IsSuccess = false,
                    Messages = { ResourcesKeys.USER_NOT_EXIST },
                    StatusCode = 500
                };
            }
            using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();

            var token = await userManager
                .GeneratePasswordResetTokenAsync(user);

            string pin = token.ExtractPin();
            user.AddUserToken(new AppUserTokenModifyModel
            {
                Value = pin,
                Token = token,
                LoginProvider = TokenTypes.FORGET_PASSWORD_TOKEN,
                Name = TokenTypes.FORGET_PASSWORD_TOKEN
            });

            _ = await context.SaveChangesAsync();

            //send email
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
            _ = emailService.Send(user.Email, TokenTypes.FORGET_PASSWORD_TOKEN, $"Your pin code is: {pin}");


            return new()
            {
                IsSuccess = true,
                Messages = { ResourcesKeys.PASSWORD_RESET_EMAIL_SENT },
                StatusCode = 200
            };

        }

        public async Task<ResultViewModel<string>> PinValidate(ValidatePinDto model)
        {

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            using var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return new ResultViewModel<string>
                {
                    IsSuccess = false,
                    Messages = { ResourcesKeys.USER_NOT_EXIST }
                };
            }

            bool isValid = false;
            string tokenToReturn = string.Empty;

            if (_env.IsDevelopment() && model.Pin == "123456")
            {
                var latestToken = await context.UserTokens.Where(e => e.UserId == user.Id && e.LoginProvider == model.Provider).OrderByDescending(e => e.Token).FirstOrDefaultAsync();
                if (latestToken != null)
                {
                    isValid = true;
                    tokenToReturn = latestToken.Token;
                    context.UserTokens.Remove(latestToken);
                }
            }

            if (!isValid)
            {
                var userToken = await context.UserTokens.FirstOrDefaultAsync(e => e.UserId == user.Id && e.LoginProvider == model.Provider && e.Value == model.Pin);
                if (userToken == null)
                {
                    _logger.LogInformation($"{DateTime.UtcNow} - Info on {nameof(PinValidate)}: Token does not exist", model);
                    return new ResultViewModel<string>
                    {
                        IsSuccess = false,
                        Messages = { ResourcesKeys.TOKEN_NOT_EXIST }
                    };
                }

                isValid = true;
                tokenToReturn = userToken.Token;
                context.UserTokens.Remove(userToken);
            }

            _ = await context.SaveChangesAsync();

            return new ResultViewModel<string>
            {
                IsSuccess = true,
                Data = tokenToReturn,
                Messages = { ResourcesKeys.OTP_VALIDATION_SUCCESS }
            };

        }


        public async Task<ResultViewModel<AccountInfoDto>> GetUserInfo(string userName)
        {
            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
            if (user == null)
            {
                return ResultViewModel<AccountInfoDto>.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            return ResultViewModel<AccountInfoDto>.Success(new AccountInfoDto
            {
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                TwoFactorEnabled = user.TwoFactorEnabled,
                PictureUrl = user.PictureUrl,
                Bio = user.Bio,
                JobTitle = user.JobTitle
            });
        }

        public async Task<AcknowledgeViewModel> VerifyPhoneNumber(string userName, VerifyPhoneNumberDto model)
        {
            if (string.IsNullOrEmpty(userName))
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            bool isValid = false;
            if (_env.IsDevelopment() && model.Otp == "123456")
            {
                isValid = true;
            }
            else
            {
                isValid = await userManager.VerifyChangePhoneNumberTokenAsync(user, model.Otp, model.PhoneNumber).ConfigureAwait(false);
            }

            if (!isValid)
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.OTP_INVALID });
            }

            user.PhoneNumber = model.PhoneNumber;
            user.PhoneNumberConfirmed = true;
            var result = await userManager.UpdateAsync(user).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            return AcknowledgeViewModel.Success(messages: new() { ResourcesKeys.DATA_SAVE_SUCCESS });
        }

        public async Task<AcknowledgeViewModel> ChangePassword(string userName, ChangePasswordDto model)
        {
            if (string.IsNullOrEmpty(userName))
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            if (model.NewPassword != model.Confirmpassword)
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.PASSWORDS_MISMATCH });
            }

            using var scope = _scopeFactory.CreateScope();
            using var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.USER_NOT_EXIST });
            }

            // Manually verify old password using the custom hasher
            if (!_passwordHasher.Verify(model.OldPassword, user.PasswordHash))
            {
                return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.PASSWORD_INVALID });
            }

            if (!string.IsNullOrEmpty(model.Otp))
            {
                if (_env.IsDevelopment() && model.Otp == "123456")
                {
                    // Skip validation in dev
                }
                else
                {
                    var otpResult = await userManager.VerifyTwoFactorTokenAsync(user, "Phone", model.Otp).ConfigureAwait(false);
                    if (!otpResult)
                    {
                        return AcknowledgeViewModel.Error(messages: new() { ResourcesKeys.OTP_INVALID });
                    }
                }
            }

            // Update password using the custom hasher and save
            user.ResetPassword(_passwordHasher.Hash(model.NewPassword));
            user.SecurityStamp = Guid.NewGuid().ToString(); // Invalidate existing sessions
            var result = await userManager.UpdateAsync(user).ConfigureAwait(false);
            
            if (!result.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            return AcknowledgeViewModel.Success(messages: new() { ResourcesKeys.DATA_SAVE_SUCCESS });
        }

        #region IDisposable
        public void Dispose(bool disposing)
        {
            // No unmanaged resources to release; never force GC.Collect() on request paths.
        }
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
