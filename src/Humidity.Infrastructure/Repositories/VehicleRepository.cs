using Humidity.Domain.Common;
using Humidity.Domain.Entities;
using Humidity.Domain.Interfaces;
using Humidity.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Humidity.Infrastructure.Repositories;

/// <summary>
/// Реализация репозитория для работы с сущностью Vehicle.
/// Наследует базовый репозиторий и добавляет специфичные методы для машин.
/// </summary>
public class VehicleRepository : BaseRepository<Vehicle>, IVehicleRepository
{
    private readonly HumidityDbContext _context;

    public VehicleRepository(HumidityDbContext context) : base(context)
    {
        _context = context;
    }

    /// <summary>
    /// Получить все машины, отсортированные по дате въезда (новые первыми).
    /// Использует AsNoTracking для повышения производительности при чтении.
    /// </summary>
    public override async Task<IEnumerable<Vehicle>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .OrderByDescending(v => v.EntryDate) // Сортировка по дате въезда
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Получить машину по идентификатору.
    /// Возвращает отслеживаемую сущность для возможности последующего обновления.
    /// </summary>
    public override async Task<Vehicle?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
    }

    /// <summary>
    /// Получить активные машины (те, у которых дата выезда ещё не установлена),
    /// отсортированные по дате въезда (новые первыми).
    /// </summary>
    public async Task<IEnumerable<Vehicle>> GetActiveVehiclesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .Where(v => v.ExitDate == null)
            .OrderByDescending(v => v.EntryDate) // Сортировка по дате въезда
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Получить страницу активных машин, отсортированных по дате въезда (новые первыми).
    /// </summary>
    public async Task<PagedResult<Vehicle>> GetActiveVehiclesPagedAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        IQueryable<Vehicle> query = _context.Vehicles
            .Where(v => v.ExitDate == null)
            .OrderByDescending(v => v.EntryDate); // Сортировка по дате въезда

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new PagedResult<Vehicle>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    /// <summary>
    /// Поиск машин по государственному номеру (регистронезависимый, частичное совпадение).
    /// </summary>
    public async Task<IEnumerable<Vehicle>> GetByPlateAsync(string plate, CancellationToken cancellationToken = default)
    {
        var searchPattern = $"%{plate}%";
        return await _context.Vehicles
            .AsNoTracking()
            .Where(v => EF.Functions.ILike(v.VehiclePlate, searchPattern))
            .OrderByDescending(v => v.EntryDate) // Сортировка
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Поиск машин по номеру пропуска (регистронезависимый, частичное совпадение).
    /// </summary>
    public async Task<IEnumerable<Vehicle>> GetByNumberAsync(string number, CancellationToken cancellationToken = default)
    {
        var searchPattern = $"%{number}%";
        return await _context.Vehicles
            .AsNoTracking()
            .Where(v => EF.Functions.ILike(v.Number, searchPattern))
            .OrderByDescending(v => v.EntryDate) // Сортировка
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Получить множество существующих идентификаторов машин из переданного списка.
    /// </summary>
    public async Task<HashSet<Guid>> GetExistingIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (!idList.Any())
            return new HashSet<Guid>();

        var existingIds = await _context.Vehicles
            .Where(v => idList.Contains(v.Id))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        return new HashSet<Guid>(existingIds);
    }

    /// <summary>
    /// Найти машину по номеру пропуска и дате создания пропуска.
    /// Используется для синхронизации с 1С для однозначной идентификации записи (резервный метод).
    /// </summary>
    /// <param name="number">Номер пропуска.</param>
    /// <param name="date">Дата создания пропуска.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Сущность Vehicle или null, если не найдена.</returns>
    public async Task<Vehicle?> GetByNumberAndDateAsync(string number, DateTimeOffset date, CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .FirstOrDefaultAsync(v => v.Number == number && v.Date == date, cancellationToken);
    }

    /// <summary>
    /// Найти машину по уникальному идентификатору 1С (ГУИД).
    /// Основной метод для контроля уникальности при синхронизации.
    /// </summary>
    /// <param name="oneCGuid">Уникальный идентификатор из 1С.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Сущность Vehicle или null, если не найдена.</returns>
    public async Task<Vehicle?> GetByOneCGuidAsync(string oneCGuid, CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .FirstOrDefaultAsync(v => v.OneCGuid == oneCGuid, cancellationToken);
    }

    /// <summary>
    /// Переопределение метода GetPagedAsync с сортировкой по EntryDate (новые первыми)
    /// и использованием AsNoTracking() для read-only запросов.
    /// </summary>
    public override async Task<PagedResult<Vehicle>> GetPagedAsync(
        int pageNumber,
        int pageSize,
        System.Linq.Expressions.Expression<Func<Vehicle, bool>>? filter = null,
        Func<IQueryable<Vehicle>, IOrderedQueryable<Vehicle>>? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        IQueryable<Vehicle> query = DbSet;

        if (filter != null)
        {
            query = query.Where(filter);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        if (orderBy != null)
        {
            query = orderBy(query);
        }
        else
        {
            // Сортировка по дате въезда (новые первыми)
            query = query.OrderByDescending(v => v.EntryDate);
        }

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new PagedResult<Vehicle>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    /// <summary>
    /// Получить страницу машин с применением фильтров:
    ///  - по поставщику (частичное совпадение, регистронезависимо);
    ///  - по статусу (активные / выехавшие / все);
    ///  - по государственному номеру (частичное совпадение);
    ///  - по ФИО водителя (частичное совпадение);
    ///  - по диапазону даты въезда (EntryDate, включительно с обеих сторон).
    ///
    /// Все фильтры применяются на стороне БД. Параметры с null не участвуют в отборе.
    /// </summary>
    public async Task<PagedResult<Vehicle>> GetFilteredPagedAsync(
        int pageNumber,
        int pageSize,
        string? counterparty,
        bool? isActive,
        string? plate,
        string? driver,
        DateTimeOffset? entryDateFrom = null,
        DateTimeOffset? entryDateTo = null,
        CancellationToken cancellationToken = default)
    {
        // Нормализация параметров пагинации
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        IQueryable<Vehicle> query = _context.Vehicles.AsNoTracking();

        // Применяем фильтры, если они заданы
        if (!string.IsNullOrWhiteSpace(counterparty))
        {
            // Регистронезависимый поиск по частичному совпадению
            query = query.Where(v => EF.Functions.ILike(v.Counterparty, $"%{counterparty}%"));
        }

        if (isActive.HasValue)
        {
            // true – только активные (ExitDate == null), false – только выехавшие
            if (isActive.Value)
                query = query.Where(v => v.ExitDate == null);
            else
                query = query.Where(v => v.ExitDate != null);
        }

        if (!string.IsNullOrWhiteSpace(plate))
        {
            query = query.Where(v => EF.Functions.ILike(v.VehiclePlate, $"%{plate}%"));
        }

        if (!string.IsNullOrWhiteSpace(driver))
        {
            query = query.Where(v => EF.Functions.ILike(v.Driver, $"%{driver}%"));
        }

        // Фильтр по диапазону даты въезда.
        // Применяем только если соответствующая граница задана.
        // Включительно с обеих сторон.
        if (entryDateFrom.HasValue)
        {
            query = query.Where(v => v.EntryDate >= entryDateFrom.Value);
        }

        if (entryDateTo.HasValue)
        {
            query = query.Where(v => v.EntryDate <= entryDateTo.Value);
        }

        // Подсчёт общего количества записей с учётом фильтров
        var totalCount = await query.CountAsync(cancellationToken);

        // Сортировка по дате въезда (новые первыми)
        var items = await query
            .OrderByDescending(v => v.EntryDate)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Vehicle>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    /// <summary>
    /// Получить информацию о разгрузке машины и показателях влажности
    /// по уникальному идентификатору 1С (ГУИД).
    /// </summary>
    /// <param name="oneCGuid">Уникальный идентификатор записи из 1С.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>DTO с информацией о разгрузке и влажности или null, если машина не найдена.</returns>
    public async Task<OneCVehicleUnloadDto?> GetUnloadInfoByOneCGuidAsync(string oneCGuid, CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.OneCGuid == oneCGuid)
            .Select(v => new OneCVehicleUnloadDto
            {
                OneCGuid = v.OneCGuid,
                BaleCount = v.BaleCount,
                DamagedBaleCount = v.DamagedBaleCount,
                WeightKg = v.WeightKg,
                StackNumber = v.StackNumber,

                AverageHumidity = v.Measurements.Any()
                    ? v.Measurements.Average(m => m.HumidityValue)
                    : (double?)null,

                MinHumidity = v.Measurements.Any()
                    ? v.Measurements.Min(m => m.HumidityValue)
                    : (double?)null,

                MaxHumidity = v.Measurements.Any()
                    ? v.Measurements.Max(m => m.HumidityValue)
                    : (double?)null
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Получить информацию о разгрузке машин и показателях влажности за период.
    /// Период фильтруется по дате создания пропуска (Vehicle.Date).
    /// </summary>
    /// <param name="from">Начало периода (включительно).</param>
    /// <param name="to">Конец периода (включительно).</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Коллекция DTO с информацией о разгрузке и влажности.</returns>
    public async Task<IEnumerable<OneCVehicleUnloadDto>> GetUnloadInfoByPeriodAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        return await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.Date >= from && v.Date <= to
                        && v.OneCGuid != null && v.OneCGuid != string.Empty)
            .Select(v => new OneCVehicleUnloadDto
            {
                OneCGuid = v.OneCGuid,
                BaleCount = v.BaleCount,
                DamagedBaleCount = v.DamagedBaleCount,
                WeightKg = v.WeightKg,
                StackNumber = v.StackNumber,

                AverageHumidity = v.Measurements.Any()
                    ? v.Measurements.Average(m => m.HumidityValue)
                    : (double?)null,

                MinHumidity = v.Measurements.Any()
                    ? v.Measurements.Min(m => m.HumidityValue)
                    : (double?)null,

                MaxHumidity = v.Measurements.Any()
                    ? v.Measurements.Max(m => m.HumidityValue)
                    : (double?)null
            })
            .OrderBy(x => x.OneCGuid)
            .ToListAsync(cancellationToken);
    }
}
