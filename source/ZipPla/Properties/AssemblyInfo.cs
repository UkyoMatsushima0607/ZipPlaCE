using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// アセンブリに関する一般情報は以下の属性セットをとおして制御されます。
// アセンブリに関連付けられている情報を変更するには、
// これらの属性値を変更してください。
[assembly: AssemblyTitle("ZipPla")]
[assembly: AssemblyDescription("")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyProduct("ZipPla")]
[assembly: AssemblyCopyright("Copyright © 2016-2017 Rio's Toolbox")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

// ComVisible を false に設定すると、その型はこのアセンブリ内で COM コンポーネントから 
// 参照不可能になります。COM からこのアセンブリ内の型にアクセスする場合は、
// その型の ComVisible 属性を true に設定してください。
[assembly: ComVisible(false)]

// このプロジェクトが COM に公開される場合、次の GUID が typelib の ID になります
[assembly: Guid("e55ad8e3-a3aa-4710-99da-4da7731e58b2")]

// アセンブリのバージョン情報は次の 4 つの値で構成されています:
//
//      メジャー バージョン
//      マイナー バージョン
//      ビルド番号
//      Revision
//
// すべての値を指定するか、下のように '*' を使ってビルドおよびリビジョン番号を 
// 既定値にすることができます:
// [assembly: AssemblyVersion("1.0.*")]
[assembly: AssemblyVersion(ZipPlaAssembly.Version)]
//[assembly: AssemblyFileVersion(ZipPlaAssembly.Version)]

static class ZipPlaAssembly
{
    // ZipPla CE: GitHub のリリースのタグ（v1.8.0 など）と同じ番号にする。起動時の更新チェック（UpdateCheck.isNewerThanThis）は
    // この番号とタグを比べる。v1.0.2〜v1.0.7 のリリースは元の作者の 1.7.2.9 のままだったので、それより大きい 1.8.0 から始める
    public const string Version = "1.8.0.0";
    public const string BetaString = null;
    //public const string BetaString = "beta";
}
