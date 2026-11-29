#include <dlfcn.h>
#include <libgen.h>
#include <limits.h>
#include <mach-o/dyld.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <nethost.h>
#include <hostfxr.h>

// Preserve the .NET command-line contract in the native executable that owns NSApplication.
int main(int argc, const char **argv) {
    char executable[PATH_MAX], directory[PATH_MAX], assembly[PATH_MAX], fxr[PATH_MAX];
    uint32_t size = sizeof(executable);
    if (_NSGetExecutablePath(executable, &size) || !realpath(executable, directory)) {
        perror("LazyTuiHub executable");
        return 1;
    }
    char *base = dirname(directory);
    snprintf(assembly, sizeof(assembly), "%s/LazyTuiHub.dll", base);
    snprintf(fxr, sizeof(fxr), "%s/libhostfxr.dylib", base);
    const char *root = base;
    if (access(fxr, R_OK) != 0) {
        root = getenv("DOTNET_ROOT");
        struct get_hostfxr_parameters options = {sizeof(options), assembly, root};
        size_t length = sizeof(fxr);
        if (get_hostfxr_path(fxr, &length, &options) != 0) {
            fprintf(stderr, "Cannot locate the .NET host. Run the development build through mise.\n");
            return 1;
        }
        if (!root) {
            // A framework-dependent fxr lives in <root>/host/fxr/<version>/.
            strlcpy(directory, fxr, sizeof(directory));
            for (int i = 0; i < 4; ++i) {
                char *slash = strrchr(directory, '/');
                if (!slash) return 1;
                *slash = '\0';
            }
            root = directory;
        }
    }
    void *library = dlopen(fxr, RTLD_NOW | RTLD_LOCAL);
    hostfxr_main_startupinfo_fn start = library ? dlsym(library, "hostfxr_main_startupinfo") : NULL;
    if (!start) {
        fprintf(stderr, "Cannot load .NET: %s\n", dlerror());
        return 1;
    }
    return start(argc, argv, executable, root, assembly);
}
