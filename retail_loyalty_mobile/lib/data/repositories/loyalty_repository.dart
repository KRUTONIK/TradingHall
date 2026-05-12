import 'package:dio/dio.dart';
import 'package:retail_loyalty_mobile/data/dtos/customer_dto.dart';
import 'package:retail_loyalty_mobile/data/dtos/history_item_dto.dart';
import 'package:retail_loyalty_mobile/data/dtos/offer_dto.dart';
import 'package:retail_loyalty_mobile/data/dtos/token_response_dto.dart';
import 'package:retail_loyalty_mobile/data/mappers/customer_mapper.dart';
import 'package:retail_loyalty_mobile/data/mappers/history_mapper.dart';
import 'package:retail_loyalty_mobile/data/mappers/offer_mapper.dart';
import 'package:retail_loyalty_mobile/data/mappers/token_mapper.dart';
import 'package:retail_loyalty_mobile/data/repositories/api_interface.dart';
import 'package:retail_loyalty_mobile/data/repositories/token_storage.dart';
import 'package:retail_loyalty_mobile/domain/models/customer.dart';
import 'package:retail_loyalty_mobile/domain/models/history_item.dart';
import 'package:retail_loyalty_mobile/domain/models/offer.dart';
import 'package:retail_loyalty_mobile/domain/models/profile_data.dart';
import 'package:retail_loyalty_mobile/domain/models/token_session.dart';

class LoyaltyRepository implements LoyaltyApiInterface {
  static const String defaultBaseUrl = String.fromEnvironment(
    'LOYALTY_API_BASE_URL',
    defaultValue: 'http://10.0.2.2:8082',
  );

  final TokenStorage _tokenStorage;
  late final Dio _dio;
  TokenSession? _session;

  LoyaltyRepository({String baseUrl = defaultBaseUrl, TokenStorage? tokenStorage})
      : _tokenStorage = tokenStorage ?? TokenStorage() {
    _dio = Dio(
      BaseOptions(
        baseUrl: baseUrl,
        connectTimeout: const Duration(seconds: 10),
        receiveTimeout: const Duration(seconds: 20),
        headers: const {'Content-Type': 'application/json'},
      ),
    );

    _dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          final token = _session?.accessToken;
          if (token != null && token.isNotEmpty) {
            options.headers['Authorization'] = 'Bearer $token';
          }
          handler.next(options);
        },
      ),
    );
  }

  Future<TokenSession?> restoreSession() async {
    _session = await _tokenStorage.read();
    return _session;
  }

  Future<void> logout() async {
    _session = null;
    await _tokenStorage.clear();
  }


  @override
  Future<Customer?> registerCustomer({
    required String phone,
    required String name,
    OnErrorCallback? onError,
  }) =>
      _guard<Customer>(
        () async {
          final response = await _dio.post(
            '/api/customers/register',
            data: {'phone': phone, 'name': name},
          );
          return CustomerDto.fromJson(_asMap(response.data)).toDomain();
        },
        onError: onError,
      );

  @override
  Future<bool> requestCustomerLoginCode({required String phone, OnErrorCallback? onError}) async {
    final result = await _guard<bool>(
      () async {
        await _dio.post('/api/auth/customers/request-code', data: {'phone': phone});
        return true;
      },
      onError: onError,
    );
    return result ?? false;
  }

  @override
  Future<TokenSession?> confirmCustomerLoginCode({
    required String phone,
    required String code,
    OnErrorCallback? onError,
  }) async {
    final session = await _guard<TokenSession>(
      () async {
        final response = await _dio.post(
          '/api/auth/customers/login',
          data: {'phone': phone, 'code': code},
        );
        final dto = TokenResponseDto.fromJson(_asMap(response.data));
        return dto.toDomain();
      },
      onError: onError,
    );

    if (session != null) {
      _session = session;
      await _tokenStorage.save(session);
    }

    return session;
  }

  @override
  Future<Customer?> loadProfile({OnErrorCallback? onError}) => _guard<Customer>(
        () async {
          final response = await _dio.get('/api/mobile/profile');
          return CustomerDto.fromJson(_asMap(response.data)).toDomain();
        },
        onError: onError,
      );

  @override
  Future<List<BonusHistoryItem>?> loadHistory({OnErrorCallback? onError}) =>
      _guard<List<BonusHistoryItem>>(
        () async {
          final response = await _dio.get('/api/mobile/history');
          return _asList(response.data)
              .map((e) => HistoryItemDto.fromJson(_asMap(e)).toDomain())
              .toList();
        },
        onError: onError,
      );

  @override
  Future<List<Offer>?> loadOffers({OnErrorCallback? onError}) => _guard<List<Offer>>(
        () async {
          final response = await _dio.get('/api/mobile/offers');
          return _asList(response.data)
              .map((e) => OfferDto.fromJson(_asMap(e)).toDomain())
              .toList();
        },
        onError: onError,
      );

  Future<ProfileData?> loadProfileData({OnErrorCallback? onError}) async {
    String? error;
    final customer = await loadProfile(onError: (message) => error = message);
    if (customer == null) {
      onError?.call(error ?? 'Не удалось загрузить профиль.');
      return null;
    }

    final history = await loadHistory(onError: (message) => error = message);
    if (history == null) {
      onError?.call(error ?? 'Не удалось загрузить историю операций.');
      return null;
    }

    return ProfileData(customer: customer, history: history);
  }

  Future<T?> _guard<T>(Future<T> Function() action, {OnErrorCallback? onError}) async {
    try {
      return await action();
    } on DioException catch (error) {
      if (error.response?.statusCode == 401) {
        await logout();
      }
      onError?.call(_extractErrorMessage(error));
      return null;
    } catch (error) {
      onError?.call('Не удалось выполнить запрос: $error');
      return null;
    }
  }

  String _extractErrorMessage(DioException error) {
    final data = error.response?.data;
    if (data is Map<String, dynamic>) {
      final message = data['message']?.toString();
      if (message != null && message.isNotEmpty) return message;
      final code = data['code']?.toString();
      if (code != null && code.isNotEmpty) return 'Ошибка сервера: $code';
    }

    if (error.type == DioExceptionType.connectionError) {
      return 'Нет соединения с сервером лояльности.';
    }

    if (error.type == DioExceptionType.connectionTimeout ||
        error.type == DioExceptionType.receiveTimeout) {
      return 'Сервер не ответил вовремя.';
    }

    final statusCode = error.response?.statusCode;
    if (statusCode != null) return 'Ошибка HTTP $statusCode.';

    return error.message ?? 'Неизвестная ошибка сети.';
  }

  Map<String, dynamic> _asMap(Object? value) {
    if (value is Map<String, dynamic>) return value;
    if (value is Map) return Map<String, dynamic>.from(value);
    return <String, dynamic>{};
  }

  List<dynamic> _asList(Object? value) {
    if (value is List) return value;
    return <dynamic>[];
  }
}
