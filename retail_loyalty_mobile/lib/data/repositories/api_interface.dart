import 'package:retail_loyalty_mobile/domain/models/customer.dart';
import 'package:retail_loyalty_mobile/domain/models/history_item.dart';
import 'package:retail_loyalty_mobile/domain/models/offer.dart';
import 'package:retail_loyalty_mobile/domain/models/token_session.dart';

typedef OnErrorCallback = void Function(String error);

abstract class LoyaltyApiInterface {
  Future<Customer?> registerCustomer({
    required String phone,
    required String name,
    OnErrorCallback? onError,
  });

  Future<bool> requestCustomerLoginCode({required String phone, OnErrorCallback? onError});

  Future<TokenSession?> confirmCustomerLoginCode({
    required String phone,
    required String code,
    OnErrorCallback? onError,
  });

  Future<Customer?> loadProfile({OnErrorCallback? onError});

  Future<List<BonusHistoryItem>?> loadHistory({OnErrorCallback? onError});

  Future<List<Offer>?> loadOffers({OnErrorCallback? onError});
}
