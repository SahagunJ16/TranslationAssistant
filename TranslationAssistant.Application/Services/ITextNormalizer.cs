namespace TranslationAssistant.Application.Services;

public interface ITextNormalizer
{
    string Normalize(string input);
    bool IsDuplicate(string currentText, string newText);
    bool IsStabilized(string currentText, string newText);
    bool HasEndOfSentence(string text);
}
