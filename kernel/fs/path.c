/* Pfade */
#include <nova/path.h>
#include <string.h>

static bool append(char *out, size_t size, size_t *length, const char *input)
{
    while (*input) {
        while (*input == '/')
            input++;
        size_t part = 0;
        while (input[part] && input[part] != '/')
            part++;
        if (part == 0)
            break;
        if (part == 2 && input[0] == '.' && input[1] == '.') {
            while (*length > 0 && out[--*length] != '/')
                ;
        } else if (part != 1 || input[0] != '.') {
            if (*length + part + 2 > size)
                return false;
            out[(*length)++] = '/';
            memcpy(out + *length, input, part);
            *length += part;
        }
        input += part;
    }
    return true;
}

bool path_resolve(const char *base, const char *input, char *out, size_t size)
{
    size_t length = 0;
    if (size < 2 || (*input != '/' && !append(out, size, &length, base))
        || !append(out, size, &length, input))
        return false;
    if (length == 0)
        out[length++] = '/';
    out[length] = '\0';
    return true;
}

const char *path_name(const char *path)
{
    const char *slash = strrchr(path, '/');
    return slash ? slash + 1 : path;
}
