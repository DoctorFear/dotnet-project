using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace AncientBook.Infrastructure.Services
{
    public class TtsAudioService : ITtsAudioService
    {
        private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromMinutes(3) };
        private readonly string _proxyUrl;
        private readonly bool _preferLocal;
        private readonly string _geminiApiKey;
        private readonly string _piperExePath;
        private readonly string _piperModelsDir;

        public TtsAudioService(IConfiguration configuration)
        {
            _proxyUrl = configuration["Tts:LocalProxyUrl"] ?? "http://127.0.0.1:5050/synthesize";
            _preferLocal = configuration.GetValue<bool>("Tts:PreferLocal");
            _geminiApiKey = configuration["Gemini:ApiKey"] ?? string.Empty;
            _piperExePath = configuration["Tts:PiperExePath"] ?? "piper";
            _piperModelsDir = configuration["Tts:PiperModelsDir"] ?? "models/piper";
        }

        public async Task<byte[]> SynthesizeSpeechAsync(string text, string gender, string language = "vi", CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Nội dung rỗng", nameof(text));

            var normalizedLang = string.IsNullOrWhiteSpace(language) ? "vi" : language.Trim().ToLowerInvariant();
            var normalizedGender = string.IsNullOrWhiteSpace(gender) ? "female" : gender.Trim().ToLowerInvariant();
            var primaryEngine = _preferLocal ? "local" : "auto";

            try
            {
                return await CallProxyAsync(text, normalizedGender, normalizedLang, primaryEngine, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested && primaryEngine != "local")
            {
                // If auto failed (e.g., 3rd-party quota/network issue), retry explicitly with offline engine
                try
                {
                    return await CallProxyAsync(text, normalizedGender, normalizedLang, "local", ct);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    return await TryDirectOfflinePiperCliAsync(text, normalizedGender, normalizedLang, ct);
                }
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                return await TryDirectOfflinePiperCliAsync(text, normalizedGender, normalizedLang, ct);
            }
        }

        private async Task<byte[]> CallProxyAsync(string text, string gender, string language, string engine, CancellationToken ct)
        {
            var payload = new
            {
                text,
                language,
                gender,
                engine,
                geminiApiKey = _geminiApiKey
            };

            using var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(_proxyUrl, jsonContent, ct);

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                throw new InvalidOperationException($"Lỗi TTS Proxy ({(int)response.StatusCode}): {err}");
            }

            return await response.Content.ReadAsByteArrayAsync(ct);
        }

        private async Task<byte[]> TryDirectOfflinePiperCliAsync(string text, string gender, string language, CancellationToken ct)
        {
            string modelFile = (language, gender) switch
            {
                ("vi", "male") => "vi_VN-csa-voice-piper-v3-medium.onnx",
                ("vi", _) => "vi_VN-csa-voice-piper-v3-medium.onnx",
                ("en", "male") => "en_US-ryan-high.onnx",
                _ => "en_US-lessac-high.onnx"
            };
            string speakerArg = (language, gender) switch
            {
                ("vi", "male") => " --speaker 2",
                ("vi", _) => " --speaker 0",
                _ => string.Empty
            };

            string modelPath = Path.Combine(_piperModelsDir, modelFile);
            if (!File.Exists(modelPath))
                throw new InvalidOperationException($"Không thể kết nối TTS Proxy và không tìm thấy model offline tại: {modelPath}");

            string tempWav = Path.Combine(Path.GetTempPath(), $"piper_{Guid.NewGuid():N}.wav");
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _piperExePath,
                    Arguments = $"--model \"{modelPath}\"{speakerArg} --output_file \"{tempWav}\"",
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Không thể khởi chạy tiến trình Piper offline.");
                await proc.StandardInput.WriteAsync(text.AsMemory(), ct);
                proc.StandardInput.Close();
                await proc.WaitForExitAsync(ct);

                if (proc.ExitCode != 0 || !File.Exists(tempWav))
                {
                    string stderr = await proc.StandardError.ReadToEndAsync(ct);
                    throw new InvalidOperationException($"Piper CLI offline lỗi ({proc.ExitCode}): {stderr}");
                }

                return await File.ReadAllBytesAsync(tempWav, ct);
            }
            finally
            {
                if (File.Exists(tempWav))
                {
                    try { File.Delete(tempWav); } catch { }
                }
            }
        }
    }
}