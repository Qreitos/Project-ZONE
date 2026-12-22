"""NET-000 only. Adapt one editor source file in a private, disposable SDK copy."""
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import sys
import tarfile

PACKAGE = "fa390a5b1e976d926906bff4c03077dd1fdbb9ba69d6fe9d8333a2b2211174eb"
EDITOR = "fb0d486f6d68d07ec0c081ec4094628c4d885018ad0501a9274362c7b8da2e03"
PATH = b"Assets/Photon/Fusion/Editor/Fusion.Unity.Editor.cs"

# The two batch initializers need a usable AssetDatabase, including on first import.
AFTER_IMPORT = """
#if UNITY_EDITOR && !FUSION_DEV
namespace Fusion.Editor {
    internal sealed class Net000FusionImport : UnityEditor.AssetPostprocessor {
        static void OnPostprocessAllAssets(string[] added, string[] deleted, string[] moved,
                                           string[] previous, bool didDomainReload) {
            if (!didDomainReload || !UnityEngine.Application.isBatchMode ||
                UnityEditor.AssetDatabase.IsAssetImportWorkerProcess()) return;
            NetworkProjectConfigUtilities.EnsureNetworkProjectConfigAssetExists();
            PhotonAppSettingsEditor.EnsurePhotonAppSettingsAssetExists();
            UnityEngine.Debug.Log("ZONE NET000 Fusion settings checked after import");
        }
    }
}
#endif
"""


def change_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError(f"Expected one occurrence of {old!r}")
    return text.replace(old, new)


def adapt_editor(source):
    if sha256(source).hexdigest() != EDITOR:
        raise ValueError("Unexpected Fusion editor source")
    text = source.decode("utf-8").replace("\r\n", "\n")
    # Unity 6000.7.1f1 adds a context Object after GUIContent. This static
    # compatibility wrapper has no inspected target. Keep the two callbacks.
    text = change_once(text,
                       "typeof(Action<,,>).MakeGenericType(\n          typeof(GUIContent), InternalGetValueFuncType,",
                       "typeof(Action<,,,>).MakeGenericType(\n          typeof(GUIContent), typeof(UnityEngine.Object), InternalGetValueFuncType,")
    text = change_once(text, "_Draw.DynamicInvoke(label, getter, setter);",
                       "_Draw.DynamicInvoke(label, null, getter, setter);")
    for method in ("EnsureNetworkProjectConfigAssetExists", "EnsurePhotonAppSettingsAssetExists"):
        signature = f"public static void {method}()"
        text = change_once(text, "[InitializeOnLoadMethod]\n    " + signature, signature)
    return (text + AFTER_IMPORT).replace("\n", "\r\n").encode("utf-8")


def prepare(sdk, output):
    data = sdk.read_bytes()
    if sha256(data).hexdigest() != PACKAGE:
        raise ValueError("Expected Fusion 2.1.4 build 2500")
    with tarfile.open(fileobj=BytesIO(data), mode="r:gz") as src:
        paths = [m.name for m in src if m.name.endswith("/pathname") and src.extractfile(m).read() == PATH]
        if len(paths) != 1:
            raise ValueError("Unexpected Fusion package layout")
        target = src.getmember(paths[0].removesuffix("pathname") + "asset")
        adapted = adapt_editor(src.extractfile(target).read())
        with tarfile.open(output, mode="x:gz") as dest:
            for member in src:
                if member == target:
                    member.size = len(adapted)
                    dest.addfile(member, BytesIO(adapted))
                else:
                    dest.addfile(member, src.extractfile(member) if member.isfile() else None)


if __name__ == "__main__":
    prepare(Path(sys.argv[1]), Path(sys.argv[2]))
