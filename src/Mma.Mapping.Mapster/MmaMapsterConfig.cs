using Mapster;
using Mma.Core.Database.Identity;
using Mma.Core.Database.Localization;
using Mma.Core.Database.LogTables;
using Mma.Core.Database.Notifications;
using Mma.Core.Database.Tables;
using Mma.Core.Models.Attachment;
using Mma.Core.Models.Identity.AppAccessControlEntry;
using Mma.Core.Models.Identity.AppFeature;
using Mma.Core.Models.Identity.AppFeatureFlag;
using Mma.Core.Models.Identity.AppRefreshToken;
using Mma.Core.Models.Identity.AppResource;
using Mma.Core.Models.Identity.AppRole;
using Mma.Core.Models.Identity.AppRoleClaim;
using Mma.Core.Models.Identity.AppUser;
using Mma.Core.Models.Identity.AppUserClaim;
using Mma.Core.Models.Identity.AppUserLogin;
using Mma.Core.Models.Identity.AppUserRole;
using Mma.Core.Models.Identity.AppUserToken;
using Mma.Core.Models.Localization.Language;
using Mma.Core.Models.Localization.Resource;
using Mma.Core.Models.LogTables;
using Mma.Core.Models.Notifications;
using Mma.Core.Models.SysSetting;

namespace Mma.Mapping.Mapster;

public sealed class MmaMapsterConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.Default.PreserveReference(true);

        config.NewConfig<AppAccessControlEntry, AppAccessControlEntryModifyModel>();
        config.NewConfig<AppAccessControlEntry, AppAccessControlEntryReadModel>();
        config.NewConfig<AppFeatureFlag, AppFeatureFlagModifyModel>();
        config.NewConfig<AppFeatureFlag, AppFeatureFlagReadModel>();
        config.NewConfig<AppFeature, AppFeatureModifyModel>();
        config.NewConfig<AppFeature, AppFeatureReadModel>();
        config.NewConfig<AppLog, AppLogModifyModel>();
        config.NewConfig<AppLog, AppLogReadModel>();
        config.NewConfig<AppRefreshToken, AppRefreshTokenModifyModel>();
        config.NewConfig<AppRefreshToken, AppRefreshTokenReadModel>();
        config.NewConfig<AppResource, AppResourceModifyModel>();
        config.NewConfig<AppResource, AppResourceReadModel>();
        config.NewConfig<AppRoleClaim, AppRoleClaimModifyModel>();
        config.NewConfig<AppRoleClaim, AppRoleClaimReadModel>();
        config.NewConfig<AppRole, AppRoleModifyModel>();
        config.NewConfig<AppRole, AppRoleReadModel>();
        config.NewConfig<AppUserClaim, AppUserClaimModifyModel>();
        config.NewConfig<AppUserClaim, AppUserClaimReadModel>();
        config.NewConfig<AppUserLogin, AppUserLoginModifyModel>();
        config.NewConfig<AppUserLogin, AppUserLoginReadModel>();
        config.NewConfig<AppUser, AppUserModifyModel>();
        config.NewConfig<AppUser, AppUserReadModel>();
        config.NewConfig<AppUserRole, AppUserRoleModifyModel>();
        config.NewConfig<AppUserRole, AppUserRoleReadModel>();
        config.NewConfig<AppUserToken, AppUserTokenModifyModel>();
        config.NewConfig<AppUserToken, AppUserTokenReadModel>();
        config.NewConfig<Attachment, AttachmentModifyModel>();
        config.NewConfig<Attachment, AttachmentReadModel>();
        config.NewConfig<Language, LanguageModifyModel>();
        config.NewConfig<Language, LanguageReadModel>();
        config.NewConfig<Notification, NotificationModifyModel>();
        config.NewConfig<Notification, NotificationReadModel>();
        config.NewConfig<NotificationStatus, NotificationStatusModifyModel>();
        config.NewConfig<NotificationStatus, NotificationStatusReadModel>();
        config.NewConfig<NotificationType, NotificationTypeModifyModel>();
        config.NewConfig<NotificationType, NotificationTypeReadModel>();
        config.NewConfig<Resource, ResourceModifyModel>();
        config.NewConfig<Resource, ResourceReadModel>();
        config.NewConfig<SysSetting, SysSettingModifyModel>();
        config.NewConfig<SysSetting, SysSettingReadModel>();
    }
}
