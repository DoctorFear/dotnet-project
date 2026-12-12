using AncientBook.Domain.Enums;

public interface ITtsDocumentExtractorService
{
    List<TtsSegmentDto> ExtractSegments(Stream fileStream, EbookPresetType presetType);
    List<TtsSegmentDto> ExtractSegments(Stream fileStream, EbookFormat format);
}