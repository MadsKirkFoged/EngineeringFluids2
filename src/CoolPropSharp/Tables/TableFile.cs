using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CoolPropSharp.Tables;

/// <summary>
/// A file with the numbers of finished tables, so that another run of a program does not have to calculate them again.
/// </summary>
/// <remarks>
/// <para>
/// It contains, in this order: a mark, the version of the library, a fingerprint of everything else that the numbers depend
/// on, the numbers, and a checksum of all of this. If any of them is not as expected, it is as if there were no file. So a
/// file can be damaged, incomplete or outdated without any effect on the results, and can be deleted at any time.
/// </para>
/// <para>
/// The version is the identification that the compiler gives to each different build. No one has to remember to raise it.
/// </para>
/// </remarks>
internal sealed class TableFile
{
    /// <summary>"CPS#" in the order of the bytes in the file.</summary>
    private const int Mark = 0x23535043;

    /// <summary>
    /// So many bytes of the fingerprint are in the name. Tables of the same fluid with another grid or reference state then
    /// have files of their own, instead of replacing each other in turn.
    /// </summary>
    private const int FingerprintInName = 8;

    private readonly string _path;
    private readonly byte[] _header;

    /// <param name="folder">The folder.</param>
    /// <param name="name">What the file contains, in a form that people can read.</param>
    /// <param name="fingerprint">A checksum of everything that the numbers depend on, except for the library itself.</param>
    public TableFile(string folder, string name, byte[] fingerprint)
    {
        string permitted = string.Join('_', name.Split(Path.GetInvalidFileNameChars()));
        _path = Path.Combine(
            folder, $"{permitted}-{Convert.ToHexString(fingerprint, 0, FingerprintInName)}.table");
        _header =
        [
            .. BitConverter.GetBytes(Mark),
            .. typeof(TableFile).Module.ModuleVersionId.ToByteArray(),
            .. fingerprint,
        ];
    }

    /// <summary>Creates the folder if it does not exist, so that a wrong path is noticed before a long calculation.</summary>
    /// <returns>Its full path.</returns>
    /// <exception cref="InvalidTableOptionsException">This is not possible.</exception>
    public static string OpenFolder(string folder)
    {
        try
        {
            return Directory.CreateDirectory(folder).FullName;
        }
        catch (Exception problem) when (IsFileProblem(problem) || problem is ArgumentException or NotSupportedException)
        {
            throw new InvalidTableOptionsException(
                $"The folder '{folder}' cannot be used for tables. {problem.Message} Name another one, in the setting TableFolder "
                + $"or where the model is created, or none to keep tables in memory only.",
                problem);
        }
    }

    /// <summary>Returns tables from the file, or calculates them and writes the file.</summary>
    /// <remarks>
    /// The file only saves time. If it cannot be written, for example because it is read-only or the disk is full, the finished
    /// tables are returned all the same, and the next run of the program calculates them again.
    /// </remarks>
    /// <param name="count">How many numbers there must be.</param>
    /// <param name="fromNumbers">Makes the tables from the numbers of the file.</param>
    /// <param name="calculate">Calculates the tables.</param>
    /// <param name="toNumbers">Returns the numbers of the tables, always in the same order.</param>
    public T ReadOrCalculate<T>(
        int count, Func<double[], T> fromNumbers, Func<T> calculate, Func<T, IEnumerable<double>> toNumbers)
    {
        if (Read(count) is { } numbers)
        {
            return fromNumbers(numbers);
        }

        T tables = calculate();
        try
        {
            Write([.. toNumbers(tables)]);
        }
        catch (Exception problem) when (IsFileProblem(problem))
        {
            // Nothing is lost except the time of the next run.
        }

        return tables;
    }

    /// <summary>Returns the numbers, or null if there is no file that fits.</summary>
    private double[]? Read(int count)
    {
        byte[] file;
        try
        {
            file = File.ReadAllBytes(_path);
        }
        catch (Exception problem) when (IsFileProblem(problem))
        {
            return null;
        }

        int length = count * sizeof(double);
        ReadOnlySpan<byte> content = file;
        bool fits = content.Length == _header.Length + length + SHA256.HashSizeInBytes
            && content.StartsWith(_header)
            && content.EndsWith(SHA256.HashData(content[..^SHA256.HashSizeInBytes]));
        return fits ? MemoryMarshal.Cast<byte, double>(content.Slice(_header.Length, length)).ToArray() : null;
    }

    /// <summary>Writes the numbers. Another program sees either the old or the new file, never a part of one.</summary>
    private void Write(double[] numbers)
    {
        byte[] content = [.. _header, .. MemoryMarshal.AsBytes(numbers.AsSpan())];
        string unfinished = InvariantText.Of($"{_path}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(unfinished, [.. content, .. SHA256.HashData(content)]);
            Replace(unfinished);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    /// <summary>
    /// Puts the finished file in its place. A virus scanner or a backup program often opens a new file for a moment, and Windows does
    /// not let it be replaced meanwhile. Without another attempt, the next run would calculate the tables again for nothing.
    /// </summary>
    private void Replace(string finished)
    {
        const int Attempts = 6;
        const int FirstWait = 20; // ms. It doubles every time, so that the attempts last 0.6 s together.
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(finished, _path, overwrite: true);
                return;
            }
            catch (Exception problem) when (IsFileProblem(problem) && attempt < Attempts - 1 && !IsReadOnly())
            {
                Thread.Sleep(FirstWait << attempt);
            }
        }
    }

    /// <summary>Whether somebody has protected the file. Then waiting does not help.</summary>
    private bool IsReadOnly() => new FileInfo(_path) is { Exists: true, IsReadOnly: true };

    private static bool IsFileProblem(Exception problem) => problem is IOException or UnauthorizedAccessException;
}
