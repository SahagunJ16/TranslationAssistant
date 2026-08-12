using System;
using System.Linq;

namespace TranslationAssistant.Core.Utils;

public static class TextUtil
{
    // Thresholds ported from Reference Repo
    public const int SHORT_THRESHOLD = 8;
    public const int MEDIUM_THRESHOLD = 15;
    public const int LONG_THRESHOLD = 30;
    public const int VERYLONG_THRESHOLD = 80;
    public const double SIM_THRESHOLD = 0.8;

    // End-of-sentence markers
    public static readonly char[] PUNC_EOS = { '.', '?', '!', '。', '？', '！' };

    /// <summary>
    /// Computes the similarity ratio between two strings using Levenshtein distance.
    /// Returns a value between 0.0 (completely different) and 1.0 (identical).
    /// </summary>
    public static double Similarity(string text1, string text2)
    {
        if (string.IsNullOrEmpty(text1) && string.IsNullOrEmpty(text2)) return 1.0;
        if (string.IsNullOrEmpty(text1) || string.IsNullOrEmpty(text2)) return 0.0;

        int len1 = text1.Length;
        int len2 = text2.Length;

        // Ensure text1 is the shorter one to minimize memory usage
        if (len1 > len2)
        {
            (text1, text2) = (text2, text1);
            (len1, len2) = (len2, len1);
        }

        int[] dp = new int[len1 + 1];

        // Initialize base cases
        for (int i = 0; i <= len1; i++)
        {
            dp[i] = i;
        }

        // DP computation
        for (int j = 1; j <= len2; j++)
        {
            int previousDiagonal = dp[0];
            dp[0] = j;

            for (int i = 1; i <= len1; i++)
            {
                int temp = dp[i];
                if (text1[i - 1] == text2[j - 1])
                {
                    dp[i] = previousDiagonal;
                }
                else
                {
                    dp[i] = Math.Min(Math.Min(dp[i - 1], dp[i]), previousDiagonal) + 1;
                }
                previousDiagonal = temp;
            }
        }

        int maxLen = Math.Max(len1, len2);
        return 1.0 - (double)dp[len1] / maxLen;
    }

    /// <summary>
    /// Truncates a string to a specified length, appending ellipsis if it exceeds the limit.
    /// </summary>
    public static string ShortenDisplaySentence(string text, int limit)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= limit)
            return text;
        return text.Substring(0, limit) + "...";
    }

    /// <summary>
    /// Attempts to replace excessive newlines with commas or spaces if the text chunks are too short.
    /// </summary>
    public static string ReplaceNewlines(string text, int threshold)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var parts = text.Split('\n');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i].Length < threshold)
            {
                // Replace with space or comma based on typical sentence structure
                // Simplified for core port: just replace with space.
                parts[i] += " ";
            }
            else
            {
                parts[i] += "\n";
            }
        }

        return string.Join("", parts).Replace(" \n", " ").Replace("\n ", "\n");
    }
}
