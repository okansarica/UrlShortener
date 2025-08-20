namespace Src.UrlShortener.Repositories;

using MongoDB.Driver;

public class BaseRepository<T> where T : class
{
	private readonly IMongoCollection<T> _collection;

	public BaseRepository(IMongoDatabase database)
	{
		var collectionName = typeof(T).Name;
		_collection = database.GetCollection<T>(collectionName);
	}

	public async Task<List<T>> GetAllAsync() =>
		await _collection.Find(_ => true).ToListAsync();

	public async Task InsertAsync(T entity) =>
		await _collection.InsertOneAsync(entity);
	
	public async Task<T?> GetByFieldAsync(string fieldName, string value)
	{
		var filter = Builders<T>.Filter.Eq(fieldName, value);
		return await _collection.Find(filter).FirstOrDefaultAsync();
	}
	
	public async Task EnsureIndexAsync(string fieldName, bool unique = false)
	{
		var indexKeys = Builders<T>.IndexKeys.Ascending(fieldName);
		var options = new CreateIndexOptions { Unique = unique };
		await _collection.Indexes.CreateOneAsync(new CreateIndexModel<T>(indexKeys, options));
	}

}
