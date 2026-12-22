/* Baut das bootfähige Festplattenabbild (läuft auf dem Entwicklungsrechner)
 * Aufruf: mkimage <image> <MiB> <stage1> <stage2> <kernel> */
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>

#define SECTOR        512
#define KERNEL_MAGIC  0x4B564F4E
#define RESERVED_AREA 2048

static void die(const char *message, const char *path)
{
    fprintf(stderr, "mkimage: %s: %s\n", path, message);
    exit(1);
}

static uint8_t *read_file(const char *path, size_t *size)
{
    FILE *file = fopen(path, "rb");
    if (!file)
        die("nicht lesbar", path);
    fseek(file, 0, SEEK_END);
    long length = ftell(file);
    rewind(file);
    if (length < 0)
        die("Größe nicht lesbar", path);
    uint8_t *data = calloc(1, (size_t)length + 1);
    if (!data || fread(data, 1, (size_t)length, file) != (size_t)length)
        die("Lesefehler", path);
    fclose(file);
    *size = (size_t)length;
    return data;
}

static uint32_t get_u32(const uint8_t *p)
{
    return (uint32_t)p[0] | (uint32_t)p[1] << 8 | (uint32_t)p[2] << 16 | (uint32_t)p[3] << 24;
}

static void put_u32(uint8_t *p, uint32_t value)
{
    for (int i = 0; i < 4; i++)
        p[i] = (uint8_t)(value >> i * 8);
}

int main(int argc, char **argv)
{
    if (argc != 6) {
        fprintf(stderr, "Aufruf: mkimage <image> <MiB> <stage1> <stage2> <kernel>\n");
        return 1;
    }
    const char *output = argv[1];
    size_t image_size = (size_t)strtoul(argv[2], NULL, 10) * 1024 * 1024;
    if (image_size < RESERVED_AREA * SECTOR)
        die("Abbild ist zu klein", output);

    /* Niemals auf echte Laufwerke schreiben */
    struct stat info;
    if (stat(output, &info) == 0 && !S_ISREG(info.st_mode))
        die("Ziel ist keine normale Datei", output);

    size_t stage1_size, stage2_size, kernel_size;
    uint8_t *stage1 = read_file(argv[3], &stage1_size);
    uint8_t *stage2 = read_file(argv[4], &stage2_size);
    uint8_t *kernel = read_file(argv[5], &kernel_size);

    if (stage1_size != SECTOR || stage1[510] != 0x55 || stage1[511] != 0xAA)
        die("kein gültiger Bootsektor", argv[3]);
    if (stage2_size != STAGE2_SECTORS * SECTOR)
        die("falsche Größe", argv[4]);
    if (kernel_size < 16 || get_u32(kernel) != KERNEL_MAGIC)
        die("kein NovaOS-Kernel", argv[5]);
    if (get_u32(kernel + 8) != kernel_size || kernel_size % 4)
        die("Größe stimmt nicht mit dem Header überein", argv[5]);
    if (KERNEL_LBA * SECTOR + kernel_size > RESERVED_AREA * SECTOR)
        die("Kernel ist zu groß", argv[5]);

    put_u32(kernel + 4, 0);
    uint32_t sum = 0;
    for (size_t i = 0; i < kernel_size; i += 4)
        sum += get_u32(kernel + i);
    put_u32(kernel + 4, 0 - sum);

    uint8_t *image = calloc(1, image_size);
    if (!image)
        die("zu wenig Speicher", output);
    memcpy(image, stage1, stage1_size);
    memcpy(image + SECTOR, stage2, stage2_size);
    memcpy(image + KERNEL_LBA * SECTOR, kernel, kernel_size);

    FILE *file = fopen(output, "wb");
    if (!file || fwrite(image, 1, image_size, file) != image_size || fclose(file) != 0)
        die("Schreibfehler", output);

    printf("%s: %zu MiB, Kernel %zu KiB\n", output, image_size >> 20, (kernel_size + 1023) / 1024);
    return 0;
}
