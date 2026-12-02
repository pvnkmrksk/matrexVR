/* Native entry point so a file manager can launch MATREX with one double-click. */
#define _POSIX_C_SOURCE 200809L
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

int main(int argc, char **argv)
{
    char path[PATH_MAX];
    const char script[] = "/.matrex-startup";
    ssize_t length = readlink("/proc/self/exe", path, sizeof(path) - 1);
    if (length < 0 || (size_t)length == sizeof(path) - 1) {
        fputs("MATREX VR: cannot locate the launch directory.\n", stderr);
        return 126;
    }
    path[length] = '\0';
    char *slash = strrchr(path, '/');
    if (!slash || (size_t)(slash - path) + sizeof(script) > sizeof(path)) {
        fputs("MATREX VR: invalid launch path.\n", stderr);
        return 126;
    }
    memcpy(slash, script, sizeof(script));
    char **arguments = calloc((size_t)argc + 2, sizeof(*arguments));
    if (!arguments) return 126;
    arguments[0] = "/bin/bash";
    arguments[1] = path;
    for (int i = 1; i < argc; ++i) arguments[i + 1] = argv[i];
    execv(arguments[0], arguments);
    perror("MATREX VR: cannot start the launcher");
    return 126;
}
