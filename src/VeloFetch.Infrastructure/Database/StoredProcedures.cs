namespace VeloFetch.Infrastructure.Database
{
    public static class StoredProcedures
    {
        public const string GetDownloadJobById = "dbo.sp_GetDownloadJobById";
        public const string GetAllDownloadJobs = "dbo.sp_GetAllDownloadJobs";
        public const string GetActiveDownloadJobs = "dbo.sp_GetActiveDownloadJobs";
        public const string AddDownloadJob = "dbo.sp_AddDownloadJob";
        public const string UpdateDownloadJob = "dbo.sp_UpdateDownloadJob";
        public const string DeleteDownloadJob = "dbo.sp_DeleteDownloadJob";

        public const string GetApplicationSetting = "dbo.sp_GetApplicationSetting";
        public const string SetApplicationSetting = "dbo.sp_SetApplicationSetting";

        public const string AddLog = "dbo.sp_AddLog";
    }
}
