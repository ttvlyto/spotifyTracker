using Npgsql;
using System;
using SpotifyTracker.Models;
namespace SpotifyTracker.Services;



public class PlayHistoryService
{
    private readonly NpgsqlDataSource _db;

    public PlayHistoryService(NpgsqlDataSource db) => _db = db;

    public async Task<List<Play>> GetRecentPlaysAsync(int limit = 50)
    {
        const string sql = """
                           SELECT p.played_at   AT TIME ZONE 'America/Los_Angeles' AS played_la,         
                           t.name AS track  FROM public.plays p  LEFT JOIN public.tracks t ON t.id = p.track_id  
                           ORDER BY p.played_at DESC LIMIT 30;
                           """;



        await using var cmd = _db.CreateCommand(sql);
        cmd.Parameters.AddWithValue(limit); 

        var results = new List<Play>();
        await using var reader = await cmd.ExecuteReaderAsync();
        Console.WriteLine("DEBUG");
        
        foreach(var play in reader)
        {
            DateTime PlayedAt = reader.GetDateTime(0);
            String Song=  reader.GetString(1);
            Play p = new Play();
            p.Song = Song;
            p.PlayedAt = PlayedAt;
            results.Add(p);
        }

        return results;


    }
}