using System;
using System.Data;
using Dapper;
using VeloFetch.Core.Entities;

namespace VeloFetch.Infrastructure.Database
{
    internal sealed class DownloadStatusTypeHandler : SqlMapper.TypeHandler<DownloadStatus>
    {
        public override DownloadStatus Parse(object value)
        {
            if (value is DownloadStatus status)
            {
                return status;
            }

            return Enum.TryParse(value?.ToString(), ignoreCase: true, out DownloadStatus parsed)
                ? parsed
                : DownloadStatus.Pending;
        }

        public override void SetValue(IDbDataParameter parameter, DownloadStatus value)
        {
            parameter.Value = value.ToString();
        }
    }
}
