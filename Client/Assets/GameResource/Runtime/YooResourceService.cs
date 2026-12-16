using System;
using YooAsset;

namespace GameResource
{
    public sealed partial class YooResourceService
    {
        public ResourcePackage Package { get; }

        public YooResourceService(ResourcePackage package)
        {
            if (package == null)
            {
                throw new ArgumentNullException(nameof(package));
            }

            if (package.InitializeStatus != EOperationStatus.Succeeded)
            {
                throw new InvalidOperationException("创建资源服务前，YooAsset 资源包必须初始化成功。");
            }
            
            Package = package;
        }
    }
}
