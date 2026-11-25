
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using DiscussionBoard.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace DiscussionBoard.Services
{
    /// <summary>
    /// Reads structured JSON log entries from the application's Logs directory.
    /// </summary>
    public class JsonLogReader : ILogReader
    {
        private readonly string _logDirectory;
        private readonly ILogger<JsonLogReader> _logger;

        public JsonLogReader(
            IWebHostEnvironment environment,
            ILogger<JsonLogReader> logger)
        {
            _logDirectory = Path.Combine(
                environment.ContentRootPath,
                "Logs");

            _logger = logger;
        }

        public IEnumerable<LogEntry> Read()
        {
            string[] logFiles;
            List<LogEntry> logs = new List<LogEntry>();

            try
            {
                logFiles = Directory.GetFiles(_logDirectory, "*.json");
            }
            catch (DirectoryNotFoundException)
            {
                _logger.LogInformation(
                    "Log directory {LogDirectory} does not exist. Returning an empty collection.",
                    _logDirectory);

                return logs;
            }
            catch (IOException e)
            {
                _logger.LogError(
                    e,
                    "Could not read log files from {LogDirectory}",
                    _logDirectory);

                throw;
            }

            foreach (string logFile in logFiles)
            {
                FileStream stream = GetFileStream(logFile);

                using StreamReader reader = new(stream);

                LoadLogs(reader, logFile, logs);
            }


            logs.Sort((first, second) =>
                second.Timestamp.CompareTo(first.Timestamp));

            return logs;
        }

        private FileStream GetFileStream(string logFile)
        {
            try
            {
                return new FileStream(
                    logFile,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
            }
            catch (IOException e)
            {
                _logger.LogError(
                    e,
                    "Could not read log file {LogFile}",
                    logFile);

                throw;
            }
        }

        private void LoadLogs(
            StreamReader reader,
            string logFile,
            List<LogEntry> logs)
        {
            while (reader.ReadLine() is { } line)
            {
                try
                {
                    LogEntry? entry =
                        JsonSerializer.Deserialize<LogEntry>(line);

                    if (entry != null)
                    {
                        logs.Add(entry);
                    }
                }
                catch (Exception e) when (
                    e is ArgumentNullException
                    or JsonException
                    or NotSupportedException)
                {
                    _logger.LogWarning(
                        e,
                        "Could not read log entry {line} in file {LogFile}",
                        line,
                        logFile);
                }
            }
        }
    }
}
