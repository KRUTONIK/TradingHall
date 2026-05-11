import 'package:retail_loyalty_mobile/data/dtos/customer_dto.dart';
import 'package:retail_loyalty_mobile/domain/models/customer.dart';

extension CustomerMapper on CustomerDto {
  Customer toDomain() => Customer(
        id: id,
        phone: phone,
        name: name,
        bonusBalance: bonusBalance,
      );
}
