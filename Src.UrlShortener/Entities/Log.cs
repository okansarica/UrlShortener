namespace Src.UrlShortener.Entities;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class Log
{
	[BsonId]
	[BsonRepresentation(BsonType.ObjectId)]
	public string Id { get; set; } = null!;
	
	public string? ShortCode { get; set; }
	public string? IpAddress { get; set; }
	public string? UserAgent { get; set; }
	public required string Message { get; set; }
	public string? RequestPath { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
