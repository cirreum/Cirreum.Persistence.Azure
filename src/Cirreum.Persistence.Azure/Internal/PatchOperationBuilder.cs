namespace Cirreum.Persistence.Internal;

using Cirreum.Persistence.Extensions;
using Microsoft.Azure.Cosmos;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

sealed class PatchOperationBuilder<TEntity>
	: IPatchOperationBuilder<TEntity>
	where TEntity : IEntity {

	/// <summary>The most operations Cosmos DB accepts in one patch.</summary>
	internal const int MaxOperations = 10;

	private int _reserved;

	/// <param name="namingPolicy">The naming policy of the stored property names.</param>
	/// <param name="reserved">Operations kept for the repository, such as the audit fields.</param>
	public PatchOperationBuilder(JsonNamingPolicy? namingPolicy = null, int reserved = 0) {
		this._namingStrategy = namingPolicy ?? JsonNamingPolicy.CamelCase;
		this._reserved = reserved;
	}

	/// <summary>Frees the reserved operations, for the repository to add its own.</summary>
	internal void ReleaseReserved() => this._reserved = 0;

	private readonly List<PatchOperation> _patchOperations = [];
	private readonly JsonNamingPolicy _namingStrategy;
	private void CanAddPatchOperation() {
		if (this._patchOperations.Count >= MaxOperations - this._reserved) {
			throw new InvalidOperationException(this._reserved == 0
				? $"A patch can hold at most {MaxOperations} operations."
				: $"A patch can hold at most {MaxOperations} operations, and {this._reserved} are kept for the audit fields of " +
				  $"{typeof(TEntity).Name}, so it allows {MaxOperations - this._reserved}.");
		}
	}

	internal readonly List<InternalPatchOperation> _rawPatchOperations = [];

	/// <inheritdoc/>
	public IReadOnlyList<PatchOperation> PatchOperations => this._patchOperations;

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Add<TValue>(Expression<Func<TEntity, TValue>> expression, TValue value) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, value, PatchOperationType.Add));
		this._patchOperations.Add(PatchOperation.Add($"/{propertyName}", value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Set<TValue>(Expression<Func<TEntity, TValue>> expression, TValue value) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, value, PatchOperationType.Set));
		this._patchOperations.Add(PatchOperation.Set($"/{propertyName}", value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Replace<TValue>(Expression<Func<TEntity, TValue>> expression, TValue value) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, value, PatchOperationType.Replace));
		this._patchOperations.Add(PatchOperation.Replace($"/{propertyName}", value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Remove<TValue>(Expression<Func<TEntity, TValue>> expression) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, null, PatchOperationType.Remove));
		this._patchOperations.Add(PatchOperation.Remove($"/{propertyName}"));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Increment<TValue>(Expression<Func<TEntity, TValue>> expression, long value) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, value, PatchOperationType.Increment));
		this._patchOperations.Add(PatchOperation.Increment($"/{propertyName}", value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> Increment<TValue>(Expression<Func<TEntity, TValue>> expression, double value) {
		this.CanAddPatchOperation();
		var property = expression.GetPropertyInfo();
		var propertyName = this.GetPropertyName(property);
		this._rawPatchOperations.Add(new InternalPatchOperation(property, value, PatchOperationType.Increment));
		this._patchOperations.Add(PatchOperation.Increment($"/{propertyName}", value));
		return this;
	}

	private string GetPropertyName(PropertyInfo propertyInfo) =>
		StoredPropertyName.Resolve(propertyInfo, this._namingStrategy)
			?? this._namingStrategy.ConvertName(propertyInfo.Name);


	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> AddByPath<TValue>(string propertyPath, TValue value) {
		this.CanAddPatchOperation();
		// Ensure the path starts with a forward slash
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), value, PatchOperationType.Add));
		this._patchOperations.Add(PatchOperation.Add(propertyPath, value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> SetByPath<TValue>(string propertyPath, TValue value) {
		this.CanAddPatchOperation();
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), value, PatchOperationType.Set));
		this._patchOperations.Add(PatchOperation.Set(propertyPath, value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> ReplaceByPath<TValue>(string propertyPath, TValue value) {
		this.CanAddPatchOperation();
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), value, PatchOperationType.Replace));
		this._patchOperations.Add(PatchOperation.Replace(propertyPath, value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> RemoveByPath(string propertyPath) {
		this.CanAddPatchOperation();
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), null, PatchOperationType.Remove));
		this._patchOperations.Add(PatchOperation.Remove(propertyPath));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> IncrementByPath(string propertyPath, long value) {
		this.CanAddPatchOperation();
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), value, PatchOperationType.Increment));
		this._patchOperations.Add(PatchOperation.Increment(propertyPath, value));
		return this;
	}

	/// <inheritdoc/>
	public IPatchOperationBuilder<TEntity> IncrementByPath(string propertyPath, double value) {
		this.CanAddPatchOperation();
		propertyPath = PatchOperationBuilder<TEntity>.EnsureLeadingSlash(propertyPath);
		this._rawPatchOperations.Add(new InternalPatchOperation(propertyPath.TrimStart('/'), value, PatchOperationType.Increment));
		this._patchOperations.Add(PatchOperation.Increment(propertyPath, value));
		return this;
	}

	private static string EnsureLeadingSlash(string propertyPath) {
		return propertyPath.StartsWith('/') ? propertyPath : $"/{propertyPath}";
	}

}