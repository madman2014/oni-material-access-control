# Material Access Control | 物资通行过滤

A mod for Oxygen Not Included that adds cargo restrictions to the existing pneumatic door. No new building is required.

## Features / 功能
- Off-gassing filter: slime, polluted dirt, oxylite, bleach stone, polluted water and materials with the native Sublimates component.
- Temperature filter: independent minimum and maximum cargo temperature, in °C.
- Both filters can be enabled simultaneously: violation of either enabled condition restricts the material.
- Select both directions or one direction. Empty-handed duplicants and compliant cargo retain normal access, subject to native permissions.
- Pre-pickup task screening: ordinary affected fetch candidates are admitted only when a candidate route has been verified. Alternative legal sources/routes can still be selected.
- Prevent local cross-door pickup and ordinary fetch delivery of restricted materials. Actual carried cargo is checked during navigation.
- 挥发物过滤、温度过滤、单向/双向设置，任一已启用条件不满足即限制物资。原版气动门直接配置，无须新建筑。
- 搬运前检查完整路线，避免小人白跑；限制隔门拾取及卸货。空手及合规物资遵守原版权限正常通行。

## Usage / 使用
Select a pneumatic door and configure its material filters in the side screen. Both filters off restores original behavior. A legal detour may still be used.
选择气动门，在侧边栏开启过滤、设置温度区间和方向。关闭两个过滤开关恢复原版逻辑。存在合法绕行路线时仍可搬运。

## Verified / 已验证
User-tested in game: ordinary storage-bin transport, bidirectional volatile filtering, temperature filtering, combined filters, cross-door pickup prevention, and Geotuner material supply. Other standard manual supply tasks (fertilization, construction, industrial ingredients) share the native FetchChore path and are expected to work, but have not been individually tested.
已实测：原版储物箱搬运、双向挥发物限制、温度及联合过滤、隔门取物限制、地质调谐仪供料。施肥、施工、工业供料等复用原版搬运接口，逻辑上覆盖，欢迎反馈实际测试结果。

## Limitations / 已知限制
- Not a gas-tight door or a guarantee against off-gassing; only controls duplicant material transfers. Auto-sweepers, pipes, conveyor rails, custom transfer systems and special pickups may fall outside coverage.
- Route verification is bounded; an uncertain affected task can be delayed, including a legal task on a complex map. Queue saturation may also delay work. No guarantee that all custom or multi-fetch behaviors are covered.
- Moono: tested with Moono, but its path-probe-repair optimization may be disabled due to the TraversePath patch. Full compatibility is not established.
- Initial public release; test on a backup save. Minimum build 764025, metadata declares ALL content; not every DLC combination has been tested.
- 不是隔气门。自动清扫器、管道、运输轨道及特殊/自定义搬运不保证覆盖。复杂地图的合法任务可能因核验预算延迟。Moono 的 path-probe-repair 优化可能自动关闭。建议备份存档。

## Installation / 安装
[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3855421824) · [GitHub Releases](https://github.com/madman2014/oni-material-access-control/releases)

Subscribe on Steam Workshop, or extract the release ZIP's MaterialAccessControl folder into Documents/Klei/OxygenNotIncluded/mods/Local, then enable it in the Mods menu and restart. Do not enable two copies (including the earlier local diagnostic version) at once. The static ID is retained for continuity.
Steam 订阅或将 ZIP 内的 MaterialAccessControl 文件夹解压到上述 Local 目录。不要同时启用旧测试版和工坊版。

## Build
On Windows with the game installed in the default Steam library, run build.ps1 using PowerShell. The build references the locally installed game and Harmony assemblies; these are not distributed. Adjust the Managed directory in the script for another library. Source and offline regression tests are included.

## License
MIT for the original mod code. Oxygen Not Included and its assets belong to their respective owners.
